using Microsoft.EntityFrameworkCore;
using PhotoHub.Application.Comments;
using PhotoHub.Application.Common.Models;
using PhotoHub.Application.Likes;

namespace PhotoHub.Application.Tests;

public sealed class CommentAndLikeServiceTests
{
    private static readonly DateTimeOffset BaseTime = new(2026, 6, 15, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task CommentService_AddAndDelete_EnforcesAuthorPhotoOwnerAndAdminAuthorization()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var scope = await TestDbContextFactory.CreateAsync(ct);

        var photoOwner = await scope.SeedUserAsync("photo_owner", ct: ct);
        var commenter = await scope.SeedUserAsync("commenter", ct: ct);
        var stranger = await scope.SeedUserAsync("stranger", ct: ct);
        var admin = await scope.SeedUserAsync("admin_user", ct: ct);
        var filter = await scope.SeedFilterAsync("pure", ct);
        var photo = await scope.SeedPhotoAsync(photoOwner.Id, filter.Id, "shot.jpg", "Test", ct: ct);

        var currentUser = new FakeCurrentUser();
        var clock = new FixedTimeProvider(BaseTime);
        var service = new CommentService(scope.DbContext, currentUser, clock);

        // Commenter posts 3 comments (one deleted by author, one by photo owner, one by admin)
        currentUser.SetUser(commenter);
        var comment1 = await service.AddAsync(photo.Id, "  First comment  ", ct);
        var comment2 = await service.AddAsync(photo.Id, "Second comment", ct);
        var comment3 = await service.AddAsync(photo.Id, "Third comment", ct);

        comment1.IsSuccess.Should().BeTrue();
        comment1.Value.Text.Should().Be("First comment");
        comment1.Value.Owner.UserName.Should().Be("commenter");
        comment2.IsSuccess.Should().BeTrue();
        comment3.IsSuccess.Should().BeTrue();

        // Stranger cannot delete comment
        currentUser.SetUser(stranger);
        var strangerDelete = await service.DeleteAsync(comment1.Value.Id, ct);
        strangerDelete.IsFailure.Should().BeTrue();
        strangerDelete.Error!.Type.Should().Be(ErrorType.Forbidden);

        // Comment author can delete their own comment
        currentUser.SetUser(commenter);
        (await service.DeleteAsync(comment1.Value.Id, ct)).IsSuccess.Should().BeTrue();

        // Photo owner can delete another user's comment on their photo
        currentUser.SetUser(photoOwner);
        (await service.DeleteAsync(comment2.Value.Id, ct)).IsSuccess.Should().BeTrue();

        // Admin can delete any comment
        currentUser.SetUser(admin, isAdmin: true);
        (await service.DeleteAsync(comment3.Value.Id, ct)).IsSuccess.Should().BeTrue();

        (await scope.DbContext.Comments.CountAsync(ct)).Should().Be(0);
    }

    [Fact]
    public async Task LikeService_LikeAndUnlike_AreIdempotent()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var scope = await TestDbContextFactory.CreateAsync(ct);

        var owner = await scope.SeedUserAsync("owner_likes", ct: ct);
        var liker = await scope.SeedUserAsync("liker_user", ct: ct);
        var filter = await scope.SeedFilterAsync("pure", ct);
        var photo = await scope.SeedPhotoAsync(owner.Id, filter.Id, "likeable.jpg", ct: ct);

        var currentUser = new FakeCurrentUser();
        currentUser.SetUser(liker);
        var service = new LikeService(scope.DbContext, currentUser, new FixedTimeProvider(BaseTime));

        // Like twice -> still exactly 1 row
        (await service.LikeAsync(photo.Id, ct)).IsSuccess.Should().BeTrue();
        (await service.LikeAsync(photo.Id, ct)).IsSuccess.Should().BeTrue();
        (await scope.DbContext.Likes.CountAsync(l => l.PhotoId == photo.Id && l.UserId == liker.Id, ct))
            .Should().Be(1);

        // Unlike twice -> succeeds both times and leaves 0 rows
        (await service.UnlikeAsync(photo.Id, ct)).IsSuccess.Should().BeTrue();
        (await service.UnlikeAsync(photo.Id, ct)).IsSuccess.Should().BeTrue();
        (await scope.DbContext.Likes.CountAsync(l => l.PhotoId == photo.Id && l.UserId == liker.Id, ct))
            .Should().Be(0);
    }
}
