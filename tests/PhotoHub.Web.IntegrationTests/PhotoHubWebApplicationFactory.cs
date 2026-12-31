using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Configuration;

namespace PhotoHub.Web.IntegrationTests;

public sealed partial class PhotoHubWebApplicationFactory : WebApplicationFactory<Program>
{
    private readonly string _tempRoot;
    private readonly string _dbPath;
    private readonly string _storageRoot;

    public PhotoHubWebApplicationFactory()
    {
        _tempRoot = Path.Combine(Path.GetTempPath(), $"photohub-int-{Guid.NewGuid():N}");
        _dbPath = Path.Combine(_tempRoot, "photohub-test.db");
        _storageRoot = Path.Combine(_tempRoot, "wwwroot");

        Directory.CreateDirectory(_tempRoot);
        Directory.CreateDirectory(_storageRoot);
    }

    public HttpClient CreateNoRedirectClient()
    {
        return CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            HandleCookies = true,
        });
    }

    public static async Task RegisterAndSignInAsync(
        HttpClient client,
        string userName,
        string email,
        string password,
        CancellationToken ct = default)
    {
        var formToken = await GetFormAntiforgeryTokenAsync(client, "/Account/Register", ct);

        using var form = new FormUrlEncodedContent(new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["UserName"] = userName,
            ["Email"] = email,
            ["Password"] = password,
            ["ConfirmPassword"] = password,
            ["__RequestVerificationToken"] = formToken,
        });

        using var response = await client.PostAsync(new Uri("/Account/Register", UriKind.Relative), form, ct);
        response.StatusCode.Should().Be(HttpStatusCode.Found);
    }

    public static async Task<string> GetFormAntiforgeryTokenAsync(
        HttpClient client,
        string path,
        CancellationToken ct = default)
    {
        using var response = await client.GetAsync(new Uri(path, UriKind.Relative), ct);
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var html = await response.Content.ReadAsStringAsync(ct);
        var match = FormTokenNameFirstRegex().Match(html);
        if (!match.Success)
        {
            match = FormTokenValueFirstRegex().Match(html);
        }

        match.Success.Should().BeTrue($"expected __RequestVerificationToken input in '{path}'");
        return WebUtility.HtmlDecode(match.Groups["token"].Value);
    }

    public static async Task<string> GetMetaCsrfTokenAsync(
        HttpClient client,
        string path,
        CancellationToken ct = default)
    {
        using var response = await client.GetAsync(new Uri(path, UriKind.Relative), ct);
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var html = await response.Content.ReadAsStringAsync(ct);
        var match = MetaCsrfTokenRegex().Match(html);
        match.Success.Should().BeTrue($"expected meta csrf-token tag in '{path}'");
        return WebUtility.HtmlDecode(match.Groups["token"].Value);
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        var sqliteConnectionString = new SqliteConnectionStringBuilder
        {
            DataSource = _dbPath,
        }.ToString();

        var overrides = new Dictionary<string, string?>(StringComparer.Ordinal)
        {
            ["Database:Provider"] = "Sqlite",
            ["ConnectionStrings:SqliteConnection"] = sqliteConnectionString,
            ["ConnectionStrings:DefaultConnection"] = sqliteConnectionString,
            ["Storage:WebRootPath"] = _storageRoot,
            ["Seed:Enabled"] = "true",
        };

        builder.UseEnvironment("Development");

        foreach (var pair in overrides)
        {
            builder.UseSetting(pair.Key, pair.Value);
        }

        builder.ConfigureAppConfiguration((_, config) =>
        {
            config.AddInMemoryCollection(overrides);
        });
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        SqliteConnection.ClearAllPools();
        TryDeleteTempDirectory(_tempRoot);
        GC.SuppressFinalize(this);
    }

    private static void TryDeleteTempDirectory(string path)
    {
        if (!Directory.Exists(path))
        {
            return;
        }

        try
        {
            Directory.Delete(path, recursive: true);
        }
        catch (IOException)
        {
            // Best-effort cleanup if OS holds a transient handle.
        }
        catch (UnauthorizedAccessException)
        {
            // Best-effort cleanup.
        }
    }

    [GeneratedRegex(
        "<input[^>]*name=\"__RequestVerificationToken\"[^>]*value=\"(?<token>[^\"]+)\"",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture,
        matchTimeoutMilliseconds: 1000)]
    private static partial Regex FormTokenNameFirstRegex();

    [GeneratedRegex(
        "<input[^>]*value=\"(?<token>[^\"]+)\"[^>]*name=\"__RequestVerificationToken\"",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture,
        matchTimeoutMilliseconds: 1000)]
    private static partial Regex FormTokenValueFirstRegex();

    [GeneratedRegex(
        "<meta[^>]*name=\"csrf-token\"[^>]*content=\"(?<token>[^\"]+)\"",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture,
        matchTimeoutMilliseconds: 1000)]
    private static partial Regex MetaCsrfTokenRegex();
}
