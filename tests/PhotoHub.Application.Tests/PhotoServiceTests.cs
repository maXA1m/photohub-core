using Microsoft.EntityFrameworkCore;
using NSubstitute;
using PhotoHub.Application.Common.Interfaces;
using PhotoHub.Application.Common.Models;
using PhotoHub.Application.Photos;
using PhotoHub.Domain.Photos;
using PhotoHub.Domain.Users;

namespace PhotoHub.Application.Tests;

public sealed class PhotoServiceTests
{
    private static readonly DateTimeOffset BaseTime = new(2026, 6, 15, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task SearchAsync_AppliesExifFiltersBeforePagination()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var scope = await TestDbContextFactory.CreateAsync(ct);

        var owner = await scope.SeedUserAsync("alice_exif", ct: ct);
        var filter = await scope.SeedFilterAsync("pure", ct);

        // Seed 6 newer photos that do NOT match target EXIF (ISO 800, f/2.8, 50mm)
        for (var i = 0; i < 6; i++)
        {
            await scope.SeedPhotoAsync(
                owner.Id,
                filter.Id,
                $"nonmatch-{i}.jpg",
                $"Non-match {i}",
                CameraMetadata.Create("Canon", "R6", iso: 100, exposure: 0.01, aperture: 4.0, focalLength: 24.0),
                BaseTime.AddMinutes(20 + i),
                ct);
        }

        // Seed 3 older photos that DO match target EXIF
        var matching1 = await scope.SeedPhotoAsync(
            owner.Id,
            filter.Id,
            "match-1.jpg",
            "Match 1",
            CameraMetadata.Create("Sony", "A7IV", iso: 800, exposure: 0.005, aperture: 2.8, focalLength: 50.0),
            BaseTime.AddMinutes(1),
            ct);
        var matching2 = await scope.SeedPhotoAsync(
            owner.Id,
            filter.Id,
            "match-2.jpg",
            "Match 2",
            CameraMetadata.Create("Sony", "A7IV", iso: 800, exposure: 0.005, aperture: 2.8, focalLength: 50.0),
            BaseTime.AddMinutes(2),
            ct);
        var matching3 = await scope.SeedPhotoAsync(
            owner.Id,
            filter.Id,
            "match-3.jpg",
            "Match 3",
            CameraMetadata.Create("Sony", "A7IV", iso: 800, exposure: 0.005, aperture: 2.8, focalLength: 50.0),
            BaseTime.AddMinutes(3),
            ct);

        var service = CreateService(scope, new FakeCurrentUser());

        // Page 0 with PageSize 2 must return the 2 newest matching photos (not filtered after taking 2 of the 6 newer non-matching photos)
        var page0 = await service.SearchAsync(
            new PhotoSearchQuery(null, Iso: 800, Exposure: null, Aperture: 2.8, FocalLength: 50.0, Page: 0, PageSize: 2),
            ct);

        page0.TotalCount.Should().Be(3);
        page0.HasMore.Should().BeTrue();
        page0.Items.Select(p => p.Id).Should().Equal(matching3.Id, matching2.Id);

        var page1 = await service.SearchAsync(
            new PhotoSearchQuery(null, Iso: 800, Exposure: null, Aperture: 2.8, FocalLength: 50.0, Page: 1, PageSize: 2),
            ct);

        page1.TotalCount.Should().Be(3);
        page1.HasMore.Should().BeFalse();
        page1.Items.Select(p => p.Id).Should().Equal(matching1.Id);
    }

    [Fact]
    public async Task GetByIdAsync_IncrementsViewsOnlyWhenRequested_AndHidesWhenOwnerBlockedViewer()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var scope = await TestDbContextFactory.CreateAsync(ct);

        var owner = await scope.SeedUserAsync("alice_owner", ct: ct);
        var viewer = await scope.SeedUserAsync("bob_viewer", ct: ct);
        var filter = await scope.SeedFilterAsync("pure", ct);
        var photo = await scope.SeedPhotoAsync(owner.Id, filter.Id, "views.jpg", "Test", ct: ct);

        var currentUser = new FakeCurrentUser();
        currentUser.SetUser(viewer);
        var service = CreateService(scope, currentUser);

        var firstRead = await service.GetByIdAsync(photo.Id, incrementViews: false, ct);
        firstRead.IsSuccess.Should().BeTrue();
        firstRead.Value.CountViews.Should().Be(0);

        var incrementedRead = await service.GetByIdAsync(photo.Id, incrementViews: true, ct);
        incrementedRead.IsSuccess.Should().BeTrue();
        incrementedRead.Value.CountViews.Should().Be(1);

        var readAgainNoIncrement = await service.GetByIdAsync(photo.Id, incrementViews: false, ct);
        readAgainNoIncrement.IsSuccess.Should().BeTrue();
        readAgainNoIncrement.Value.CountViews.Should().Be(1);

        // Owner blocks viewer -> viewer can no longer see photo
        scope.DbContext.UserBlocks.Add(UserBlock.Create(owner.Id, viewer.Id, BaseTime));
        await scope.DbContext.SaveChangesAsync(ct);

        var blockedRead = await service.GetByIdAsync(photo.Id, incrementViews: true, ct);
        blockedRead.IsFailure.Should().BeTrue();
        blockedRead.Error!.Type.Should().Be(ErrorType.NotFound);

        // Views must not have been incremented while blocked
        var persistedViews = await scope.DbContext.Photos
            .AsNoTracking()
            .Where(p => p.Id == photo.Id)
            .Select(p => p.ViewsCount)
            .SingleAsync(ct);
        persistedViews.Should().Be(1);
    }

    [Fact]
    public async Task UpdateAsync_And_DeleteAsync_EnforceOwnershipAndAdminAuthorization()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var scope = await TestDbContextFactory.CreateAsync(ct);

        var owner = await scope.SeedUserAsync("alice_owner", ct: ct);
        var stranger = await scope.SeedUserAsync("stranger_user", ct: ct);
        var admin = await scope.SeedUserAsync("site_admin", ct: ct);
        var pureFilter = await scope.SeedFilterAsync("pure", ct);
        _ = await scope.SeedFilterAsync("lark", ct);

        var photoForOwner = await scope.SeedPhotoAsync(owner.Id, pureFilter.Id, "owner-photo.jpg", "Original", ct: ct);
        var photoForAdmin = await scope.SeedPhotoAsync(owner.Id, pureFilter.Id, "admin-photo.jpg", "For admin", ct: ct);

        var currentUser = new FakeCurrentUser();
        var fileStorage = Substitute.For<IFileStorage>();
        var service = CreateService(scope, currentUser, fileStorage);

        // Stranger is forbidden from updating or deleting
        currentUser.SetUser(stranger);
        var strangerUpdate = await service.UpdateAsync(
            photoForOwner.Id,
            new UpdatePhotoRequest("lark", "Hacked", "street", null, null, null, null, null, null),
            ct);
        strangerUpdate.IsFailure.Should().BeTrue();
        strangerUpdate.Error!.Type.Should().Be(ErrorType.Forbidden);

        var strangerDelete = await service.DeleteAsync(photoForOwner.Id, ct);
        strangerDelete.IsFailure.Should().BeTrue();
        strangerDelete.Error!.Type.Should().Be(ErrorType.Forbidden);
        await fileStorage.DidNotReceiveWithAnyArgs().DeletePhotoAsync(default!, default!, ct);

        // Owner can update and delete their own photo
        currentUser.SetUser(owner);
        var ownerUpdate = await service.UpdateAsync(
            photoForOwner.Id,
            new UpdatePhotoRequest("lark", "Updated by owner", "#nature #sunset", "Nikon", "Z6", 200, 0.01, 2.0, 35.0),
            ct);
        ownerUpdate.IsSuccess.Should().BeTrue();
        ownerUpdate.Value.Filter.Should().Be("lark");
        ownerUpdate.Value.Description.Should().Be("Updated by owner");
        ownerUpdate.Value.Tags.Select(t => t.Name).Should().BeEquivalentTo(["nature", "sunset"]);

        var ownerDelete = await service.DeleteAsync(photoForOwner.Id, ct);
        ownerDelete.IsSuccess.Should().BeTrue();
        await fileStorage.Received(1).DeletePhotoAsync(owner.UserName, "owner-photo.jpg", ct);

        // Admin can update and delete another user's photo
        currentUser.SetUser(admin, isAdmin: true);
        var adminUpdate = await service.UpdateAsync(
            photoForAdmin.Id,
            new UpdatePhotoRequest("pure", "Moderated", null, null, null, null, null, null, null),
            ct);
        adminUpdate.IsSuccess.Should().BeTrue();
        adminUpdate.Value.Description.Should().Be("Moderated");

        var adminDelete = await service.DeleteAsync(photoForAdmin.Id, ct);
        adminDelete.IsSuccess.Should().BeTrue();
        await fileStorage.Received(1).DeletePhotoAsync(owner.UserName, "admin-photo.jpg", ct);
    }

    [Fact]
    public async Task CreateAsync_MergesExifMetadataAndResolvesExistingAndNewTags()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var scope = await TestDbContextFactory.CreateAsync(ct);

        var owner = await scope.SeedUserAsync("alice_creator", ct: ct);
        _ = await scope.SeedFilterAsync("pure", ct);
        scope.DbContext.Tags.Add(Tag.Create("street"));
        await scope.DbContext.SaveChangesAsync(ct);

        var currentUser = new FakeCurrentUser();
        currentUser.SetUser(owner);

        var exifFromFile = CameraMetadata.Create("Fujifilm", "X-T5", 640, 0.004, 1.4, 35.0);
        var imageInspector = Substitute.For<IImageInspector>();
        imageInspector.InspectPhotoAsync(Arg.Any<Stream>(), "upload.jpg", Arg.Any<long>(), ct)
            .Returns(Result<InspectedImage>.Success(new InspectedImage(".jpg", exifFromFile)));

        var fileStorage = Substitute.For<IFileStorage>();
        fileStorage.SavePhotoAsync(owner.UserName, Arg.Any<Stream>(), ".jpg", ct)
            .Returns(Result<string>.Success("saved-001.jpg"));

        var service = CreateService(scope, currentUser, fileStorage, imageInspector);

        // Explicit Manufacturer & Iso override EXIF; omitted Model/Exposure/Aperture/FocalLength fall back to EXIF
        var request = new CreatePhotoRequest(
            Filter: "pure",
            Description: "Evening walk",
            Tags: "#Street, Night, street, Urban",
            Manufacturer: "CustomMake",
            Model: null,
            Iso: 1600,
            Exposure: null,
            Aperture: null,
            FocalLength: null);

        await using var stream = new MemoryStream([0xFF, 0xD8, 0xFF, 0xE0]);
        var result = await service.CreateAsync(request, stream, "upload.jpg", stream.Length, ct);

        result.IsSuccess.Should().BeTrue();
        result.Value.Path.Should().Be("saved-001.jpg");
        result.Value.Camera.Manufacturer.Should().Be("CustomMake");
        result.Value.Camera.Model.Should().Be("X-T5");
        result.Value.Camera.Iso.Should().Be(1600);
        result.Value.Camera.Exposure.Should().Be(0.004);
        result.Value.Camera.Aperture.Should().Be(1.4);
        result.Value.Camera.FocalLength.Should().Be(35.0);
        result.Value.Tags.Select(t => t.Name).Should().BeEquivalentTo(["street", "night", "urban"]);

        // Existing 'street' tag was reused rather than duplicated
        var totalStreetTags = await scope.DbContext.Tags.CountAsync(t => t.Name == "street", ct);
        totalStreetTags.Should().Be(1);
    }

    [Fact]
    public async Task CreateAsync_WhenInspectionFails_DoesNotWriteToStorage()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var scope = await TestDbContextFactory.CreateAsync(ct);

        var owner = await scope.SeedUserAsync("alice_invalid_img", ct: ct);
        _ = await scope.SeedFilterAsync("pure", ct);

        var currentUser = new FakeCurrentUser();
        currentUser.SetUser(owner);

        var imageInspector = Substitute.For<IImageInspector>();
        imageInspector.InspectPhotoAsync(Arg.Any<Stream>(), "fake.jpg", Arg.Any<long>(), ct)
            .Returns(Result<InspectedImage>.Failure(Error.Validation("image.unsupported_format", "Invalid image.")));

        var fileStorage = Substitute.For<IFileStorage>();
        var service = CreateService(scope, currentUser, fileStorage, imageInspector);

        var request = new CreatePhotoRequest("pure", "Desc", null, null, null, null, null, null, null);
        await using var stream = new MemoryStream([0x3C, 0x73, 0x63, 0x72]);

        var result = await service.CreateAsync(request, stream, "fake.jpg", stream.Length, ct);

        result.IsFailure.Should().BeTrue();
        result.Error!.Code.Should().Be("image.unsupported_format");
        await fileStorage.DidNotReceiveWithAnyArgs().SavePhotoAsync(default!, default!, default!, ct);
    }

    [Fact]
    public async Task CreateAsync_WhenDomainOrPersistenceFailsAfterFileSave_DeletesOrphanedStorageFile()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var scope = await TestDbContextFactory.CreateAsync(ct);

        var owner = await scope.SeedUserAsync("alice_orphan", ct: ct);
        _ = await scope.SeedFilterAsync("pure", ct);

        var currentUser = new FakeCurrentUser();
        currentUser.SetUser(owner);

        var imageInspector = Substitute.For<IImageInspector>();
        imageInspector.InspectPhotoAsync(Arg.Any<Stream>(), "good.jpg", Arg.Any<long>(), ct)
            .Returns(Result<InspectedImage>.Success(new InspectedImage(".jpg", CameraMetadata.Empty)));

        var fileStorage = Substitute.For<IFileStorage>();
        fileStorage.SavePhotoAsync(owner.UserName, Arg.Any<Stream>(), ".jpg", ct)
            .Returns(Result<string>.Success("orphan-file.jpg"));

        var service = CreateService(scope, currentUser, fileStorage, imageInspector);

        // Description exceeds MaxDescriptionLength, causing Photo.Create to throw DomainException AFTER SavePhotoAsync
        var request = new CreatePhotoRequest(
            Filter: "pure",
            Description: new string('z', Photo.MaxDescriptionLength + 1),
            Tags: null,
            Manufacturer: null,
            Model: null,
            Iso: null,
            Exposure: null,
            Aperture: null,
            FocalLength: null);

        await using var stream = new MemoryStream([0xFF, 0xD8, 0xFF, 0xE0]);
        var result = await service.CreateAsync(request, stream, "good.jpg", stream.Length, ct);

        result.IsFailure.Should().BeTrue();
        result.Error!.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("photo.description_too_long");

        await fileStorage.Received(1).DeletePhotoAsync(owner.UserName, "orphan-file.jpg", CancellationToken.None);
        (await scope.DbContext.Photos.CountAsync(ct)).Should().Be(0);
    }

    private static PhotoService CreateService(
        TestDbScope scope,
        ICurrentUser currentUser,
        IFileStorage? fileStorage = null,
        IImageInspector? imageInspector = null,
        TimeProvider? timeProvider = null)
    {
        return new PhotoService(
            scope.DbContext,
            currentUser,
            fileStorage ?? Substitute.For<IFileStorage>(),
            imageInspector ?? Substitute.For<IImageInspector>(),
            timeProvider ?? new FixedTimeProvider(BaseTime));
    }
}
