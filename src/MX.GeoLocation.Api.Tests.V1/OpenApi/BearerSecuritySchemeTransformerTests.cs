using Microsoft.AspNetCore.Authentication;
using Microsoft.OpenApi;
using Moq;
using MX.GeoLocation.LookupWebApi.OpenApi;

namespace MX.GeoLocation.Api.Tests.V1.OpenApi;

[Trait("Category", "Unit")]
public class BearerSecuritySchemeTransformerTests
{
    [Fact]
    public async Task TransformAsync_BearerSchemeExists_AddsDocumentAndOperationSecurity()
    {
        var schemes = new Mock<IAuthenticationSchemeProvider>();
        schemes.Setup(provider => provider.GetAllSchemesAsync())
            .ReturnsAsync([new AuthenticationScheme("Bearer", "Bearer", typeof(AuthenticationHandler<AuthenticationSchemeOptions>))]);

        var operation = new OpenApiOperation();
        var document = new OpenApiDocument
        {
            Paths = new OpenApiPaths
            {
                ["/lookup"] = new OpenApiPathItem
                {
                    Operations = new Dictionary<HttpMethod, OpenApiOperation>
                    {
                        [HttpMethod.Get] = operation
                    }
                }
            }
        };
        var transformer = new BearerSecuritySchemeTransformer(schemes.Object);

        await transformer.TransformAsync(document, null!, CancellationToken.None);

        var components = document.Components;
        Assert.NotNull(components);
        var securitySchemes = components.SecuritySchemes;
        Assert.NotNull(securitySchemes);
        var securityScheme = Assert.IsAssignableFrom<IOpenApiSecurityScheme>(securitySchemes["Bearer"]);
        Assert.Equal(SecuritySchemeType.Http, securityScheme.Type);
        Assert.Equal("bearer", securityScheme.Scheme);

        var requirement = Assert.Single(operation.Security);
        var securitySchemeReference = Assert.Single(requirement.Keys);
        Assert.Equal("Bearer", securitySchemeReference.Reference.Id);
    }
}
