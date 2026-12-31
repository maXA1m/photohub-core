using PhotoHub.Domain.Common;
using PhotoHub.Domain.Photos;

namespace PhotoHub.Domain.Tests;

public sealed class PhotoTests
{
    private static readonly DateTimeOffset FixedUtcNow = new(2026, 6, 15, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Create_WithValidInputs_InitializesPhotoAndNormalizesOptionalDescription()
    {
        var camera = CameraMetadata.Create("Fujifilm", "X-T5", 400, 0.004, 2.0, 35.0);

        var photo = Photo.Create(10, 2, "  sunset.jpg  ", "  Golden hour  ", camera, FixedUtcNow);

        photo.OwnerId.Should().Be(10);
        photo.FilterId.Should().Be(2);
        photo.FileName.Should().Be("sunset.jpg");
        photo.Description.Should().Be("Golden hour");
        photo.ViewsCount.Should().Be(0);
        photo.CreatedAtUtc.Should().Be(FixedUtcNow);
        photo.Camera.Should().Be(camera);
    }

    [Fact]
    public void Create_WithWhitespaceDescription_NormalizesDescriptionToNull()
    {
        var photo = Photo.Create(10, 1, "frame.jpg", "   ", null, FixedUtcNow);

        photo.Description.Should().BeNull();
        photo.Camera.Should().Be(CameraMetadata.Empty);
    }

    [Fact]
    public void Create_WithInvalidArguments_ThrowsDomainException()
    {
        var badOwner = () => Photo.Create(0, 1, "a.jpg", null, null, FixedUtcNow);
        badOwner.Should().Throw<DomainException>().Which.Code.Should().Be("user.invalid_id");

        var badFilter = () => Photo.Create(1, 0, "a.jpg", null, null, FixedUtcNow);
        badFilter.Should().Throw<DomainException>().Which.Code.Should().Be("filter.invalid_id");

        var emptyFile = () => Photo.Create(1, 1, "  ", null, null, FixedUtcNow);
        emptyFile.Should().Throw<DomainException>().Which.Code.Should().Be("photo.empty_file_name");

        var longDescription = () => Photo.Create(1, 1, "a.jpg", new string('d', Photo.MaxDescriptionLength + 1), null, FixedUtcNow);
        longDescription.Should().Throw<DomainException>().Which.Code.Should().Be("photo.description_too_long");
    }

    [Fact]
    public void UpdateDetails_WithValidInputs_UpdatesFilterDescriptionAndCamera()
    {
        var photo = Photo.Create(10, 1, "a.jpg", "Initial", null, FixedUtcNow);
        var updatedCamera = CameraMetadata.Create("Sony", "A7IV", 800, 0.01, 1.8, 50.0);

        photo.UpdateDetails(3, "  Updated caption  ", updatedCamera);

        photo.FilterId.Should().Be(3);
        photo.Description.Should().Be("Updated caption");
        photo.Camera.Should().Be(updatedCamera);
    }

    [Fact]
    public void ReplaceTags_DeduplicatesAndReplacesExistingTags()
    {
        var photo = Photo.Create(10, 1, "a.jpg", null, null, FixedUtcNow);

        photo.ReplaceTags([1, 2, 2, 3, 1]);
        photo.PhotoTags.Select(pt => pt.TagId).Should().BeEquivalentTo([1, 2, 3]);

        photo.ReplaceTags([2, 4, 5]);
        photo.PhotoTags.Select(pt => pt.TagId).Should().BeEquivalentTo([2, 4, 5]);
    }

    [Fact]
    public void ReplaceTags_WhenDistinctTagCountExceedsMaxTags_ThrowsDomainException()
    {
        var photo = Photo.Create(10, 1, "a.jpg", null, null, FixedUtcNow);
        var tooManyTags = Enumerable.Range(1, Photo.MaxTags + 1);

        var act = () => photo.ReplaceTags(tooManyTags);

        act.Should().Throw<DomainException>()
            .Which.Code.Should().Be("photo.too_many_tags");
    }

    [Fact]
    public void ReplaceTags_WithExactlyMaxTagsPlusDuplicates_Succeeds()
    {
        var photo = Photo.Create(10, 1, "a.jpg", null, null, FixedUtcNow);

        photo.ReplaceTags([1, 2, 3, 4, 5, 6, 1, 6]);

        photo.PhotoTags.Select(pt => pt.TagId).Should().BeEquivalentTo([1, 2, 3, 4, 5, 6]);
    }

    [Fact]
    public void AddLike_And_RemoveLike_AreIdempotent()
    {
        var photo = Photo.Create(10, 1, "a.jpg", null, null, FixedUtcNow);

        photo.AddLike(20, FixedUtcNow).Should().BeTrue();
        photo.AddLike(20, FixedUtcNow.AddMinutes(1)).Should().BeFalse();
        photo.Likes.Should().ContainSingle(l => l.UserId == 20);

        photo.RemoveLike(20).Should().BeTrue();
        photo.RemoveLike(20).Should().BeFalse();
        photo.Likes.Should().BeEmpty();
    }

    [Fact]
    public void AddComment_WithValidText_TrimsAndAddsComment()
    {
        var photo = Photo.Create(10, 1, "a.jpg", null, null, FixedUtcNow);

        var comment = photo.AddComment(25, "  Great composition!  ", FixedUtcNow);

        comment.AuthorId.Should().Be(25);
        comment.Text.Should().Be("Great composition!");
        comment.CreatedAtUtc.Should().Be(FixedUtcNow);
        photo.Comments.Should().ContainSingle().Which.Should().BeSameAs(comment);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void AddComment_WithEmptyOrWhitespaceText_ThrowsDomainException(string text)
    {
        var photo = Photo.Create(10, 1, "a.jpg", null, null, FixedUtcNow);

        var act = () => photo.AddComment(25, text, FixedUtcNow);

        act.Should().Throw<DomainException>()
            .Which.Code.Should().Be("comment.empty_text");
    }

    [Fact]
    public void AddComment_WithTextExceedingMaxLength_ThrowsDomainException()
    {
        var photo = Photo.Create(10, 1, "a.jpg", null, null, FixedUtcNow);
        var tooLong = new string('c', Comment.MaxTextLength + 1);

        var act = () => photo.AddComment(25, tooLong, FixedUtcNow);

        act.Should().Throw<DomainException>()
            .Which.Code.Should().Be("comment.text_too_long");
    }

    [Theory]
    [InlineData(10, false, true)]
    [InlineData(99, true, true)]
    [InlineData(99, false, false)]
    public void CanEditOrDelete_EnforcesOwnerOrAdminPolicy(int actorUserId, bool isAdmin, bool expected)
    {
        var photo = Photo.Create(10, 1, "a.jpg", null, null, FixedUtcNow);

        photo.CanEditOrDelete(actorUserId, isAdmin).Should().Be(expected);
    }

    [Theory]
    [InlineData(25, false, true)]  // comment author
    [InlineData(10, false, true)]  // photo owner
    [InlineData(99, true, true)]   // admin
    [InlineData(99, false, false)] // stranger
    public void CanDeleteComment_EnforcesAuthorPhotoOwnerOrAdminPolicy(int actorUserId, bool isAdmin, bool expected)
    {
        var photo = Photo.Create(10, 1, "a.jpg", null, null, FixedUtcNow);
        var comment = photo.AddComment(25, "Nice shot", FixedUtcNow);

        photo.CanDeleteComment(comment, actorUserId, isAdmin).Should().Be(expected);
    }
}
