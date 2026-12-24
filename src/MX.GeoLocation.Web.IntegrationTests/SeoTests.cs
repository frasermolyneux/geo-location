using System.Net;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace MX.GeoLocation.Web.IntegrationTests;

public class SeoTests
{
    [Theory]
    [InlineData("/", "IP Geolocation and Location Lookup", "Find your approximate location")]
    [InlineData("/Home/LookupAddress", "IP Address Lookup", "Look up an IP address or domain")]
    [InlineData("/Home/IntelligenceLookup", "IP Intelligence Lookup", "Explore geographic location")]
    [InlineData("/Home/BatchLookup", "Batch Lookup", "Look up geographic and intelligence information")]
    [InlineData("/Home/Privacy", "Privacy Policy", "Learn how GeoLocation collects")]
    [InlineData("/Home/RemoveData", "Remove My Data", "Request removal of cached GeoLocation data")]
    public async Task PublicLandingPagesHaveSpecificMetadataAndCanonicalUrl(string path, string title, string description)
    {
        await using var app = new WebAppFactory("Production");
        await app.StartAsync();
        using var client = new HttpClient { BaseAddress = new Uri(app.BaseUrl) };
        client.DefaultRequestHeaders.Add("CF-Connecting-IP", "8.8.8.8");

        var response = await client.GetAsync(path);
        var html = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains($"<title>{title} - GeoLocation</title>", html);
        Assert.Contains(description, html);
        var canonical = Regex.Match(html, "rel=\"canonical\" href=\"([^\"]+)\"");
        Assert.True(canonical.Success);
        Assert.Equal($"https://www.geo-location.net{path}", WebUtility.HtmlDecode(canonical.Groups[1].Value));
        Assert.DoesNotContain("content=\"noindex\"", html);
        if (path == "/")
        {
            Assert.Matches(@"IP Geolocation and Location Lookup\s*</h1>", html);
            Assert.Contains("We've detected the location of", html);
        }
    }

    [Theory]
    [InlineData("/Home/LookupAddress/8.8.8.8")]
    [InlineData("/Home/LookupAddress?id=8.8.8.8")]
    [InlineData("/Home/LookupAddress/203.0.113.1")]
    [InlineData("/Home/LookupAddress?id=203.0.113.1")]
    public async Task AddressSpecificLookupsAreNotIndexed(string path)
    {
        await using var app = new WebAppFactory("Production");
        await app.StartAsync();
        using var client = new HttpClient { BaseAddress = new Uri(app.BaseUrl) };

        var html = await client.GetStringAsync(path);

        Assert.Contains("<meta name=\"robots\" content=\"noindex\"", html);
        Assert.DoesNotContain("rel=\"canonical\"", html);
    }

    [Fact]
    public async Task LookupPostResponseIsNotIndexed()
    {
        await using var app = new WebAppFactory("Production");
        await app.StartAsync();
        using var client = new HttpClient { BaseAddress = new Uri(app.BaseUrl) };
        var form = await client.GetStringAsync("/Home/LookupAddress");
        var token = Regex.Match(form, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"");
        Assert.True(token.Success);

        using var content = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token.Groups[1].Value,
            ["AddressData"] = "8.8.8.8",
        });
        var response = await client.PostAsync("/Home/LookupAddress", content);
        var html = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("<meta name=\"robots\" content=\"noindex\"", html);
        Assert.DoesNotContain("rel=\"canonical\"", html);
    }

    [Fact]
    public async Task ProductionRobotsAndSitemapAdvertiseOnlyCanonicalLandingPages()
    {
        await using var app = new WebAppFactory("Production");
        await app.StartAsync();
        using var client = new HttpClient { BaseAddress = new Uri(app.BaseUrl) };

        var robots = await client.GetStringAsync("/robots.txt");
        var xml = XDocument.Parse(await client.GetStringAsync("/sitemap.xml"));
        XNamespace ns = "http://www.sitemaps.org/schemas/sitemap/0.9";
        var urls = xml.Descendants(ns + "loc").Select(element => element.Value).ToArray();

        Assert.Contains("Sitemap: https://www.geo-location.net/sitemap.xml", robots);
        Assert.DoesNotContain("Disallow:", robots, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(
        [
            "https://www.geo-location.net/",
            "https://www.geo-location.net/Home/LookupAddress",
            "https://www.geo-location.net/Home/IntelligenceLookup",
            "https://www.geo-location.net/Home/BatchLookup",
            "https://www.geo-location.net/Home/Privacy",
            "https://www.geo-location.net/Home/RemoveData",
        ], urls);
    }

    [Fact]
    public async Task DevelopmentDoesNotAdvertiseProductionSitemapOrIndexPages()
    {
        await using var app = new WebAppFactory();
        await app.StartAsync();
        using var client = new HttpClient { BaseAddress = new Uri(app.BaseUrl) };

        var robots = await client.GetStringAsync("/robots.txt");
        var sitemap = await client.GetAsync("/sitemap.xml");
        var html = await client.GetStringAsync("/Home/LookupAddress");

        Assert.DoesNotContain("Sitemap:", robots, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(HttpStatusCode.NotFound, sitemap.StatusCode);
        Assert.Contains("<meta name=\"robots\" content=\"noindex\"", html);
        Assert.DoesNotContain("rel=\"canonical\"", html);
    }
}
