using System.Net;
using System.Text.Json;

namespace PhotoHub.Web.IntegrationTests;

public sealed class PublicEndpointsTests(PhotoHubWebApplicationFactory factory)
    : IClassFixture<PhotoHubWebApplicationFactory>
{
    private readonly PhotoHubWebApplicationFactory _factory = factory;

    [Fact]
    public async Task HealthEndpoint_ReturnsOkHealthyPayload()
    {
        var ct = TestContext.Current.CancellationToken;
        using var client = _factory.CreateNoRedirectClient();

        using var response = await client.GetAsync(new Uri("/health", UriKind.Relative), ct);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var json = await response.Content.ReadAsStringAsync(ct);
        using var doc = JsonDocument.Parse(json);
        doc.RootElement.GetProperty("status").GetString().Should().Be("healthy");
    }

    [Fact]
    public async Task CoverPage_ReturnsOkWithBulmaMarker()
    {
        var ct = TestContext.Current.CancellationToken;
        using var client = _factory.CreateNoRedirectClient();

        using var response = await client.GetAsync(new Uri("/", UriKind.Relative), ct);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var html = await response.Content.ReadAsStringAsync(ct);
        html.Should().Contain("bulma.min.css");
        html.Should().Contain("PhotoHub");
    }

    [Theory]
    [InlineData("/photos")]
    [InlineData("/about")]
    [InlineData("/Account/Login")]
    [InlineData("/Account/Register")]
    public async Task PublicLayoutPages_ReturnOkWithExpectedHtmlMarkers(string path)
    {
        var ct = TestContext.Current.CancellationToken;
        using var client = _factory.CreateNoRedirectClient();

        using var response = await client.GetAsync(new Uri(path, UriKind.Relative), ct);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var html = await response.Content.ReadAsStringAsync(ct);
        html.Should().Contain("csrf-token");
        html.Should().Contain("importmap");
        html.Should().Contain("bulma.min.css");
    }

    [Fact]
    public async Task PublicPhotosApi_ReturnsCamelCaseJsonWithoutLegacyReferenceMetadata()
    {
        var ct = TestContext.Current.CancellationToken;
        using var client = _factory.CreateNoRedirectClient();

        using var response = await client.GetAsync(new Uri("/api/photos", UriKind.Relative), ct);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var json = await response.Content.ReadAsStringAsync(ct);
        json.Should().NotContain("\"$id\"");
        json.Should().NotContain("\"$values\"");

        using var doc = JsonDocument.Parse(json);
        var items = doc.RootElement.GetProperty("items");
        items.ValueKind.Should().Be(JsonValueKind.Array);
        items.GetArrayLength().Should().BeGreaterThan(0);
        items[0].GetProperty("id").GetInt32().Should().BeGreaterThan(0);
    }

    [Theory]
    [InlineData("/api/tags")]
    [InlineData("/api/filters")]
    public async Task PublicReferenceApis_ReturnCamelCaseJsonWithoutLegacyReferenceMetadata(string path)
    {
        var ct = TestContext.Current.CancellationToken;
        using var client = _factory.CreateNoRedirectClient();

        using var response = await client.GetAsync(new Uri(path, UriKind.Relative), ct);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var json = await response.Content.ReadAsStringAsync(ct);
        json.Should().NotContain("\"$id\"");
        json.Should().NotContain("\"$values\"");

        using var doc = JsonDocument.Parse(json);
        doc.RootElement.ValueKind.Should().Be(JsonValueKind.Array);
        doc.RootElement.GetArrayLength().Should().BeGreaterThan(0);
        doc.RootElement[0].GetProperty("id").GetInt32().Should().BeGreaterThan(0);
        doc.RootElement[0].GetProperty("name").GetString().Should().NotBeNullOrWhiteSpace();
    }

    [Theory]
    [InlineData("/api/photos/feed")]
    [InlineData("/api/users/me/bookmarks")]
    public async Task ProtectedApiEndpoints_WhenUnauthenticated_Return401UnauthorizedNotRedirect(string path)
    {
        var ct = TestContext.Current.CancellationToken;
        using var client = _factory.CreateNoRedirectClient();

        using var response = await client.GetAsync(new Uri(path, UriKind.Relative), ct);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }
}
