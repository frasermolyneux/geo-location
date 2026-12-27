using Azure.Identity;
using Azure.Data.Tables;
using Microsoft.ApplicationInsights.AspNetCore.Extensions;
using Microsoft.ApplicationInsights.Extensibility;
using Microsoft.Identity.Web;

using MaxMind.GeoIP2;

using MX.GeoLocation.LookupWebApi;
using MX.GeoLocation.LookupWebApi.OpenApi;
using MX.GeoLocation.LookupWebApi.Repositories;
using MX.GeoLocation.LookupWebApi.Services;

using MX.GeoLocation.LookupWebApi.HealthChecks;
using Asp.Versioning;
using Microsoft.ApplicationInsights.WindowsServer.Channel.Implementation;
using MX.Observability.ApplicationInsights.AspNetCore;
using Scalar.AspNetCore;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Diagnostics.HealthChecks;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSingleton<ITelemetryInitializer, TelemetryInitializer>();
builder.Services.AddLogging();
builder.Services.AddMemoryCache();

//https://learn.microsoft.com/en-us/azure/azure-monitor/app/sampling-classic-api#configure-sampling-settings
builder.Services.Configure<TelemetryConfiguration>(telemetryConfiguration =>
{
    var telemetryProcessorChainBuilder = telemetryConfiguration.DefaultTelemetrySink.TelemetryProcessorChainBuilder;
    telemetryProcessorChainBuilder.UseAdaptiveSampling(
        settings: new SamplingPercentageEstimatorSettings
        {
            InitialSamplingPercentage = 5,
            MinSamplingPercentage = 5,
            MaxSamplingPercentage = 60
        },
        callback: null,
        excludedTypes: "Exception");
    telemetryProcessorChainBuilder.Build();
});
builder.Services.AddApplicationInsightsTelemetry(new ApplicationInsightsServiceOptions
{
    EnableAdaptiveSampling = false,
});
builder.Services.AddObservability();

builder.Services.AddMicrosoftIdentityWebApiAuthentication(builder.Configuration);

builder.Services.AddControllersWithViews().AddJsonOptions(options =>
{
    options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
    options.JsonSerializerOptions.ReferenceHandler = ReferenceHandler.IgnoreCycles;
});

// Configure API versioning
builder.Services.AddApiVersioning(options =>
{
#pragma warning disable AV0011 // Keep the default API version explicit.
    options.DefaultApiVersion = new ApiVersion(1, 0);
#pragma warning restore AV0011
    options.AssumeDefaultVersionWhenUnspecified = true;
    options.ReportApiVersions = true;
    // Configure URL path versioning
    options.ApiVersionReader = new UrlSegmentApiVersionReader();
})
.AddApiExplorer(options =>
{
    // Format the version as "'v'major.minor" (e.g. v1.0, v1.1)
    options.GroupNameFormat = "'v'VV";
    options.SubstituteApiVersionInUrl = true;
});

// Configure OpenAPI
builder.Services.AddOpenApi("v1.0", options =>
{
    options.OpenApiVersion = Microsoft.OpenApi.OpenApiSpecVersion.OpenApi3_0;
    options.AddDocumentTransformer<BearerSecuritySchemeTransformer>();
    options.AddDocumentTransformer<StripVersionPrefixTransformer>();
});

builder.Services.AddOpenApi("v1.1", options =>
{
    options.OpenApiVersion = Microsoft.OpenApi.OpenApiSpecVersion.OpenApi3_0;
    options.AddDocumentTransformer<BearerSecuritySchemeTransformer>();
    options.AddDocumentTransformer<StripVersionPrefixTransformer>();
});

builder.Services.AddSingleton<TableServiceClient>(sp =>
{
    var configuration = sp.GetRequiredService<IConfiguration>();
    var tableEndpoint = configuration["Storage:TableEndpoint"];
    return string.IsNullOrWhiteSpace(tableEndpoint)
        ? throw new InvalidOperationException("Storage:TableEndpoint is not configured.")
        : new TableServiceClient(new Uri(tableEndpoint), new DefaultAzureCredential());
});

builder.Services.AddSingleton<ITableStorageGeoLocationRepository, TableStorageGeoLocationRepository>();
builder.Services.AddSingleton<IMaxMindGeoLocationRepository, MaxMindGeoLocationRepository>();
builder.Services.AddSingleton<IHostnameResolver, HostnameResolver>();
builder.Services.AddSingleton<IGeoLookupService, GeoLookupService>();

// ProxyCheck integration
builder.Services.AddHttpClient("ProxyCheck", client =>
{
    client.Timeout = TimeSpan.FromSeconds(10);
});
builder.Services.AddSingleton<IProxyCheckRepository, ProxyCheckRepository>();
builder.Services.AddSingleton<IProxyCheckCacheRepository, ProxyCheckCacheRepository>();
builder.Services.AddSingleton<IIpIntelligenceService, IpIntelligenceService>();

builder.Services.AddSingleton<WebServiceClient>(sp =>
{
    var configuration = sp.GetRequiredService<IConfiguration>();
    var userIdString = configuration["maxmind_userid"];
    if (!int.TryParse(userIdString, out var userId))
    {
        throw new InvalidOperationException($"The 'maxmind_userid' configuration value '{userIdString}' is not a valid integer.");
    }

    var licenseKey = configuration["maxmind_apikey"] ?? throw new InvalidOperationException("The 'maxmind_apikey' configuration value is not set.");
    var handler = new SocketsHttpHandler
    {
        PooledConnectionLifetime = TimeSpan.FromMinutes(5)
    };
    return new WebServiceClient(userId, licenseKey, httpMessageHandler: handler);
});

builder.Services.AddHealthChecks()
    .AddCheck("self", () => HealthCheckResult.Healthy(), ["live"])
    .AddAzureTable(
        name: "azure-table-storage",
        tags: ["dependency"])
    .AddCheck<MaxMindConfigurationHealthCheck>(
        name: "maxmind-configuration",
        tags: ["dependency"])
    .AddCheck<MaxMindAvailabilityHealthCheck>(
        name: "maxmind-availability",
        tags: ["dependency"]);

var app = builder.Build();

// Configure the HTTP request pipeline.
#pragma warning disable AV0030 // Documents are mapped by the explicit version names above.
app.MapOpenApi();
#pragma warning restore AV0030
app.MapScalarApiReference();

app.UseHttpsRedirection();

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.MapGet("/", () => Results.Ok()).ExcludeFromDescription();

app.Run();
