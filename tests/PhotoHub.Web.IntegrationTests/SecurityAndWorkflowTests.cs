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

    [Fact]
    public async Task CommentsAndReports_WithCsrfToken_ValidateAndPersistCleanly()
    {
        var ct = TestContext.Current.CancellationToken;
        using var client = _factory.CreateNoRedirectClient();

        var userName = $"cmt_{Guid.NewGuid():N}"[..16];
        await PhotoHubWebApplicationFactory.RegisterAndSignInAsync(
            client,
            userName,
            $"{userName}@example.test",
            "TestPass123",
            ct);

        var photoId = await GetFirstPhotoIdAsync(client, ct);
        var csrfToken = await PhotoHubWebApplicationFactory.GetMetaCsrfTokenAsync(client, "/photos", ct);

        // 1. Post comment (verifies AddCommentRequest model validation succeeds without record metadata exception)
        int commentId;
        using (var postReq = new HttpRequestMessage(HttpMethod.Post, $"/api/photos/{photoId}/comments"))
        {
            postReq.Headers.Add("X-CSRF-TOKEN", csrfToken);
            postReq.Content = new StringContent(
                """{"text":"Sharp lighting and composition!"}""",
                Encoding.UTF8,
                "application/json");

            using var postRes = await client.SendAsync(postReq, ct);
            postRes.StatusCode.Should().Be(HttpStatusCode.Created);

            var commentJson = await postRes.Content.ReadAsStringAsync(ct);
            using var doc = JsonDocument.Parse(commentJson);
            commentId = doc.RootElement.GetProperty("id").GetInt32();
            commentId.Should().BeGreaterThan(0);
            doc.RootElement.GetProperty("text").GetString().Should().Be("Sharp lighting and composition!");
        }

        // 2. Delete comment
        using (var delReq = new HttpRequestMessage(HttpMethod.Delete, $"/api/comments/{commentId}"))
        {
            delReq.Headers.Add("X-CSRF-TOKEN", csrfToken);
            using var delRes = await client.SendAsync(delReq, ct);
            delRes.StatusCode.Should().Be(HttpStatusCode.NoContent);
        }

        // 3. Report photo (verifies CreateReportRequest model validation succeeds)
        using (var repReq = new HttpRequestMessage(HttpMethod.Post, $"/api/photos/{photoId}/reports"))
        {
            repReq.Headers.Add("X-CSRF-TOKEN", csrfToken);
            repReq.Content = new StringContent(
                """{"reason":"Duplicate test upload"}""",
                Encoding.UTF8,
                "application/json");

            using var repRes = await client.SendAsync(repReq, ct);
            repRes.StatusCode.Should().Be(HttpStatusCode.NoContent);
        }
    }

    [Fact]
    public async Task UploadPhoto_WithEmbeddedExifJpeg_ExtractsAndPersistsCameraMetadata()
    {
        var ct = TestContext.Current.CancellationToken;
        using var client = _factory.CreateNoRedirectClient();

        var userName = $"exif_{Guid.NewGuid():N}"[..16];
        await PhotoHubWebApplicationFactory.RegisterAndSignInAsync(
            client,
            userName,
            $"{userName}@example.test",
            "TestPass123",
            ct);

        var exifJpeg = BuildExifJpegBytes();
        using var uploadResponse = await UploadPhotoAsync(client, exifJpeg, "camera-shot.jpg", "EXIF auto-detect test", ct);
        uploadResponse.StatusCode.Should().Be(HttpStatusCode.Found);

        var photoId = ExtractPhotoIdFromLocation(uploadResponse.Headers.Location!.ToString());

        using var detailsResponse = await client.GetAsync(new Uri($"/api/photos/{photoId}", UriKind.Relative), ct);
        detailsResponse.StatusCode.Should().Be(HttpStatusCode.OK);

        var json = await detailsResponse.Content.ReadAsStringAsync(ct);
        using var doc = JsonDocument.Parse(json);
        var camera = doc.RootElement.GetProperty("camera");
        camera.GetProperty("manufacturer").GetString().Should().Be("Fujifilm");
        camera.GetProperty("model").GetString().Should().Be("X-T5");
        camera.GetProperty("iso").GetInt32().Should().Be(400);
        camera.GetProperty("exposure").GetDouble().Should().BeApproximately(0.004, 0.0001);
        camera.GetProperty("aperture").GetDouble().Should().BeApproximately(2.8, 0.01);
        camera.GetProperty("focalLength").GetDouble().Should().BeApproximately(35.0, 0.1);
    }

    [Fact]
    public async Task Login_WithEmailOrWhitespaceAroundUserName_Succeeds()
    {
        var ct = TestContext.Current.CancellationToken;
        using var client = _factory.CreateNoRedirectClient();

        var userName = $"mail_{Guid.NewGuid():N}"[..16];
        var email = $"{userName}@example.test";
        const string Password = "TestPass123";

        await PhotoHubWebApplicationFactory.RegisterAndSignInAsync(client, userName, email, Password, ct);

        using var emailClient = _factory.CreateNoRedirectClient();
        var token = await PhotoHubWebApplicationFactory.GetFormAntiforgeryTokenAsync(emailClient, "/Account/Login", ct);
        using var form = new FormUrlEncodedContent(new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["UserName"] = $"  {email}  ",
            ["Password"] = Password,
            ["RememberMe"] = "false",
            ["__RequestVerificationToken"] = token,
        });

        using var loginResponse = await emailClient.PostAsync(new Uri("/Account/Login", UriKind.Relative), form, ct);
        loginResponse.StatusCode.Should().Be(HttpStatusCode.Found);
        loginResponse.Headers.Location?.ToString().Should().Be("/");
    }

    [Fact]
    public async Task ManageIndex_WhenAuthenticated_ReturnsOk_AndSettingsLinkLivesOnProfile()
    {
        var ct = TestContext.Current.CancellationToken;
        using var client = _factory.CreateNoRedirectClient();

        var userName = $"mng_{Guid.NewGuid():N}"[..16];
        await PhotoHubWebApplicationFactory.RegisterAndSignInAsync(
            client,
            userName,
            $"{userName}@example.test",
            "TestPass123",
            ct);

        using (var manageResponse = await client.GetAsync(new Uri("/Manage/Index", UriKind.Relative), ct))
        {
            manageResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        }

        using (var shortManageResponse = await client.GetAsync(new Uri("/Manage", UriKind.Relative), ct))
        {
            shortManageResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        }

        using (var profileResponse = await client.GetAsync(new Uri($"/users/{userName}", UriKind.Relative), ct))
        {
            profileResponse.StatusCode.Should().Be(HttpStatusCode.OK);
            var html = await profileResponse.Content.ReadAsStringAsync(ct);
            html.Should().Contain("/Manage/Index");
            html.Should().Contain("Settings");
        }
    }

    private static byte[] BuildExifJpegBytes()
    {
        using var tiff = new MemoryStream();
        using (var w = new BinaryWriter(tiff, Encoding.ASCII, leaveOpen: true))
        {
            // Little-endian TIFF header: "II", 42, IFD0 offset = 8
            w.Write((byte)'I');
            w.Write((byte)'I');
            w.Write((ushort)42);
            w.Write((uint)8);

            // IFD0 at offset 8: 3 entries (Make, Model, ExifIFDPointer) -> 2 + 3*12 + 4 = 42 bytes -> ends at 50
            const uint MakeOffset = 50;
            var makeBytes = Encoding.ASCII.GetBytes("Fujifilm\0"); // 9 bytes -> pad to even (10)
            const uint ModelOffset = MakeOffset + 10; // 60
            var modelBytes = Encoding.ASCII.GetBytes("X-T5\0"); // 5 bytes -> pad to even (6)
            const uint ExifIfdOffset = ModelOffset + 6; // 66

            w.Write((ushort)3);
            // Tag 0x010F Make (ASCII = 2)
            w.Write((ushort)0x010F);
            w.Write((ushort)2);
            w.Write((uint)makeBytes.Length);
            w.Write(MakeOffset);
            // Tag 0x0110 Model (ASCII = 2)
            w.Write((ushort)0x0110);
            w.Write((ushort)2);
            w.Write((uint)modelBytes.Length);
            w.Write(ModelOffset);
            // Tag 0x8769 ExifOffset (LONG = 4)
            w.Write((ushort)0x8769);
            w.Write((ushort)4);
            w.Write((uint)1);
            w.Write(ExifIfdOffset);
            w.Write((uint)0); // Next IFD offset

            w.Write(makeBytes);
            w.Write((byte)0); // align to 60
            w.Write(modelBytes);
            w.Write((byte)0); // align to 66

            // ExifSubIFD at offset 66: 4 entries -> 2 + 4*12 + 4 = 54 bytes -> ends at 120
            const uint ExposureOffset = ExifIfdOffset + 54; // 120
            const uint FNumberOffset = ExposureOffset + 8;  // 128
            const uint FocalOffset = FNumberOffset + 8;     // 136

            w.Write((ushort)4);
            // Tag 0x829A ExposureTime (RATIONAL = 5): 1/250
            w.Write((ushort)0x829A);
            w.Write((ushort)5);
            w.Write((uint)1);
            w.Write(ExposureOffset);
            // Tag 0x829D FNumber (RATIONAL = 5): 28/10
            w.Write((ushort)0x829D);
            w.Write((ushort)5);
            w.Write((uint)1);
            w.Write(FNumberOffset);
            // Tag 0x8827 ISOSpeedRatings (SHORT = 3): inline value 400
            w.Write((ushort)0x8827);
            w.Write((ushort)3);
            w.Write((uint)1);
            w.Write((ushort)400);
            w.Write((ushort)0);
            // Tag 0x920A FocalLength (RATIONAL = 5): 35/1
            w.Write((ushort)0x920A);
            w.Write((ushort)5);
            w.Write((uint)1);
            w.Write(FocalOffset);
            w.Write((uint)0); // Next IFD offset

            // Rational payloads
            w.Write((uint)1);
            w.Write((uint)250);
            w.Write((uint)28);
            w.Write((uint)10);
            w.Write((uint)35);
            w.Write((uint)1);
        }

        var tiffBytes = tiff.ToArray();
        var app1PayloadLength = 2 + 6 + tiffBytes.Length; // length field + "Exif\0\0" + TIFF

        using var jpeg = new MemoryStream();
        jpeg.Write([0xFF, 0xD8]); // SOI
        jpeg.Write([0xFF, 0xE1, (byte)(app1PayloadLength >> 8), (byte)(app1PayloadLength & 0xFF)]);
        jpeg.Write("Exif\0\0"u8);
        jpeg.Write(tiffBytes);
        jpeg.Write([0xFF, 0xD9]); // EOI
        return jpeg.ToArray();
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
