using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace PhotoHub.Web.IntegrationTests;

public sealed partial class SecurityAndWorkflowTests(PhotoHubWebApplicationFactory factory)
    : IClassFixture<PhotoHubWebApplicationFactory>
{
    private static readonly byte[] MinimalValidJpegBytes =
    [
        0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10,
        0x4A, 0x46, 0x49, 0x46, 0x00, 0x01,
        0x01, 0x00, 0x00, 0x01, 0x00, 0x01,
        0x00, 0x00, 0xFF, 0xD9,
    ];

    private readonly PhotoHubWebApplicationFactory _factory = factory;

    [Fact]
    public async Task Register_WithValidAntiforgeryToken_SignsInAndCreatesDomainProfile()
    {
        var ct = TestContext.Current.CancellationToken;
        using var client = _factory.CreateNoRedirectClient();

        var userName = $"reg_{Guid.NewGuid():N}"[..16];
        await PhotoHubWebApplicationFactory.RegisterAndSignInAsync(
            client,
            userName,
            $"{userName}@example.test",
            "TestPass123",
            ct);

        using var profileResponse = await client.GetAsync(new Uri($"/users/{userName}", UriKind.Relative), ct);
        profileResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var profileHtml = await profileResponse.Content.ReadAsStringAsync(ct);
        profileHtml.Should().Contain(userName);

        // Authenticated API call succeeds instead of returning 401
        using var feedResponse = await client.GetAsync(new Uri("/api/photos/feed", UriKind.Relative), ct);
        feedResponse.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task ApiLikeMutation_EnforcesCsrfHeaderValidation()
    {
        var ct = TestContext.Current.CancellationToken;
        using var client = _factory.CreateNoRedirectClient();

        var userName = $"csrf_{Guid.NewGuid():N}"[..16];
        await PhotoHubWebApplicationFactory.RegisterAndSignInAsync(
            client,
            userName,
            $"{userName}@example.test",
            "TestPass123",
            ct);

        var seededPhotoId = await GetFirstPhotoIdAsync(client, ct);
        var likeUri = new Uri($"/api/photos/{seededPhotoId}/likes", UriKind.Relative);

        // Missing X-CSRF-TOKEN -> 400 Bad Request
        using var withoutCsrfResponse = await client.PostAsync(likeUri, content: null, ct);
        withoutCsrfResponse.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        // Valid X-CSRF-TOKEN -> 204 No Content
        var csrfToken = await PhotoHubWebApplicationFactory.GetMetaCsrfTokenAsync(client, "/photos", ct);
        using var requestWithCsrf = new HttpRequestMessage(HttpMethod.Post, likeUri);
        requestWithCsrf.Headers.Add("X-CSRF-TOKEN", csrfToken);

        using var withCsrfResponse = await client.SendAsync(requestWithCsrf, ct);
        withCsrfResponse.StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task PhotoUpload_RejectsFakeJpegPayloadAndAcceptsMinimalValidJpeg()
    {
        var ct = TestContext.Current.CancellationToken;
        using var client = _factory.CreateNoRedirectClient();

        var userName = $"up_{Guid.NewGuid():N}"[..16];
        await PhotoHubWebApplicationFactory.RegisterAndSignInAsync(
            client,
            userName,
            $"{userName}@example.test",
            "TestPass123",
            ct);

        // 1. Fake .jpg containing HTML <script> bytes must be rejected and NOT create a photo
        var fakePayload = Encoding.UTF8.GetBytes("<html><body><script>alert('xss')</script></body></html>");
        using (var fakeResponse = await UploadPhotoAsync(client, fakePayload, "evil.jpg", "Fake image", ct))
        {
            fakeResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        }

        using (var userPhotosAfterFake = await client.GetAsync(new Uri($"/api/users/{userName}/photos", UriKind.Relative), ct))
        {
            userPhotosAfterFake.StatusCode.Should().Be(HttpStatusCode.OK);
            var json = await userPhotosAfterFake.Content.ReadAsStringAsync(ct);
            using var doc = JsonDocument.Parse(json);
            doc.RootElement.GetProperty("totalCount").GetInt32().Should().Be(0);
        }

        // 2. Minimal valid JPEG succeeds and redirects to /photos/{id}
        using var validResponse = await UploadPhotoAsync(client, MinimalValidJpegBytes, "valid.jpg", "Authentic JPEG", ct);
        validResponse.StatusCode.Should().Be(HttpStatusCode.Found);

        var location = validResponse.Headers.Location?.ToString();
        location.Should().NotBeNull();
        var photoId = ExtractPhotoIdFromLocation(location!);
        photoId.Should().BeGreaterThan(0);

        using var createdPhotoResponse = await client.GetAsync(new Uri($"/api/photos/{photoId}", UriKind.Relative), ct);
        createdPhotoResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var createdJson = await createdPhotoResponse.Content.ReadAsStringAsync(ct);
        using var createdDoc = JsonDocument.Parse(createdJson);
        createdDoc.RootElement.GetProperty("description").GetString().Should().Be("Authentic JPEG");
    }

    [Fact]
    public async Task PhotoEditAndDelete_DenyNonOwnerIdorAttemptsAndKeepPhotoIntact()
    {
        var ct = TestContext.Current.CancellationToken;

        // User A creates a valid photo
        using var userAClient = _factory.CreateNoRedirectClient();
        var userAName = $"own_{Guid.NewGuid():N}"[..16];
        await PhotoHubWebApplicationFactory.RegisterAndSignInAsync(
            userAClient,
            userAName,
            $"{userAName}@example.test",
            "TestPass123",
            ct);

        const string OriginalDescription = "User A protected photo";
        int photoId;
        using (var uploadResponse = await UploadPhotoAsync(userAClient, MinimalValidJpegBytes, "protected.jpg", OriginalDescription, ct))
        {
            uploadResponse.StatusCode.Should().Be(HttpStatusCode.Found);
            photoId = ExtractPhotoIdFromLocation(uploadResponse.Headers.Location!.ToString());
        }

        // User B signs in with a separate client/cookie jar
        using var userBClient = _factory.CreateNoRedirectClient();
        var userBName = $"atk_{Guid.NewGuid():N}"[..16];
        await PhotoHubWebApplicationFactory.RegisterAndSignInAsync(
            userBClient,
            userBName,
            $"{userBName}@example.test",
            "TestPass123",
            ct);

        // 1. GET /photos/edit/{id} -> denied
        using (var getEditResponse = await userBClient.GetAsync(new Uri($"/photos/edit/{photoId}", UriKind.Relative), ct))
        {
            AssertAccessDenied(getEditResponse);
        }

        // 2. POST /photos/edit/{id} with User B's valid antiforgery token -> denied
        var userBToken = await PhotoHubWebApplicationFactory.GetFormAntiforgeryTokenAsync(userBClient, "/photos/create", ct);
        using (var editForm = new FormUrlEncodedContent(new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["Filter"] = "pure",
            ["Description"] = "Tampered by User B",
            ["__RequestVerificationToken"] = userBToken,
        }))
        using (var postEditResponse = await userBClient.PostAsync(new Uri($"/photos/edit/{photoId}", UriKind.Relative), editForm, ct))
        {
            AssertAccessDenied(postEditResponse);
        }

        // 3. POST /photos/delete/{id} with User B's valid antiforgery token -> denied
        using (var deleteForm = new FormUrlEncodedContent(new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["__RequestVerificationToken"] = userBToken,
        }))
        using (var postDeleteResponse = await userBClient.PostAsync(new Uri($"/photos/delete/{photoId}", UriKind.Relative), deleteForm, ct))
        {
            AssertAccessDenied(postDeleteResponse);
        }

        // 4. Verify User A's photo still exists with its original description
        using var verifyResponse = await userAClient.GetAsync(new Uri($"/api/photos/{photoId}", UriKind.Relative), ct);
        verifyResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var verifyJson = await verifyResponse.Content.ReadAsStringAsync(ct);
        using var verifyDoc = JsonDocument.Parse(verifyJson);
        verifyDoc.RootElement.GetProperty("description").GetString().Should().Be(OriginalDescription);
    }

    private static async Task<HttpResponseMessage> UploadPhotoAsync(
        HttpClient client,
        byte[] fileBytes,
        string fileName,
        string description,
        CancellationToken ct)
    {
        var formToken = await PhotoHubWebApplicationFactory.GetFormAntiforgeryTokenAsync(client, "/photos/create", ct);

        using var multipart = new MultipartFormDataContent();
        multipart.Add(new StringContent(formToken), "__RequestVerificationToken");
        multipart.Add(new StringContent("pure"), "Filter");
        multipart.Add(new StringContent(description), "Description");
        multipart.Add(new StringContent("#test"), "Tags");

        using var fileContent = new ByteArrayContent(fileBytes);
        fileContent.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
        multipart.Add(fileContent, "file", fileName);

        return await client.PostAsync(new Uri("/photos/create", UriKind.Relative), multipart, ct);
    }

    private static async Task<int> GetFirstPhotoIdAsync(HttpClient client, CancellationToken ct)
    {
        using var response = await client.GetAsync(new Uri("/api/photos", UriKind.Relative), ct);
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var json = await response.Content.ReadAsStringAsync(ct);
        using var doc = JsonDocument.Parse(json);
        return doc.RootElement.GetProperty("items")[0].GetProperty("id").GetInt32();
    }

    private static int ExtractPhotoIdFromLocation(string location)
    {
        var match = PhotoDetailsLocationRegex().Match(location);
        match.Success.Should().BeTrue($"expected redirect location to match '/photos/{{id}}', got '{location}'");
        return int.Parse(match.Groups["id"].Value, CultureInfo.InvariantCulture);
    }

    private static void AssertAccessDenied(HttpResponseMessage response)
    {
        response.StatusCode.Should().BeOneOf(HttpStatusCode.Forbidden, HttpStatusCode.Found);
        if (response.StatusCode == HttpStatusCode.Found)
        {
            response.Headers.Location?.ToString().Should().Contain("/Account/AccessDenied");
        }
    }

    [GeneratedRegex(
        "/photos/(?<id>\\d+)$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture,
        matchTimeoutMilliseconds: 1000)]
    private static partial Regex PhotoDetailsLocationRegex();
}
