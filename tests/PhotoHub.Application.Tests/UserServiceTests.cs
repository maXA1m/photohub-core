using NSubstitute;
using PhotoHub.Application.Common.Interfaces;
using PhotoHub.Application.Common.Models;
using PhotoHub.Application.Users;
using PhotoHub.Domain.Users;

namespace PhotoHub.Application.Tests;

public sealed class UserServiceTests
{
    private static readonly DateTimeOffset BaseTime = new(2026, 6, 15, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task FollowBlockAndProfile_ManageRelationshipsAndSeverFollowingsOnBlock()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var scope = await TestDbContextFactory.CreateAsync(ct);

        var alice = await scope.SeedUserAsync("alice", "Alice A", BaseTime, ct);
        var bob = await scope.SeedUserAsync("bob", "Bob B", BaseTime.AddMinutes(1), ct);
        var charlie = await scope.SeedUserAsync("charlie", "Charlie C", BaseTime.AddMinutes(2), ct);

        var currentUser = new FakeCurrentUser();
        var clock = new FixedTimeProvider(BaseTime);
        var service = CreateService(scope, currentUser, clock);

        // Alice follows Bob and Charlie; Bob follows Alice (mutual with Alice)
        currentUser.SetUser(alice);
        (await service.FollowAsync("bob", ct)).IsSuccess.Should().BeTrue();
        (await service.FollowAsync("charlie", ct)).IsSuccess.Should().BeTrue();
        // Repeated follow is idempotent
        (await service.FollowAsync("bob", ct)).IsSuccess.Should().BeTrue();

        currentUser.SetUser(bob);
        (await service.FollowAsync("alice", ct)).IsSuccess.Should().BeTrue();

        // Bob views Alice's profile -> IsFollowed true, Followers=[bob], Followings=[bob, charlie], Mutuals=[bob]
        var aliceProfileAsBob = await service.GetProfileAsync("alice", ct);
        aliceProfileAsBob.IsSuccess.Should().BeTrue();
        aliceProfileAsBob.Value.IsFollowed.Should().BeTrue();
        aliceProfileAsBob.Value.IsBlocked.Should().BeFalse();
        aliceProfileAsBob.Value.IsBlockedBy.Should().BeFalse();
        aliceProfileAsBob.Value.Followers.Select(u => u.UserName).Should().Equal("bob");
        aliceProfileAsBob.Value.Followings.Select(u => u.UserName).Should().BeEquivalentTo(["bob", "charlie"]);
        aliceProfileAsBob.Value.Mutuals.Select(u => u.UserName).Should().Equal("bob");

        // Alice blocks Bob -> must sever BOTH Alice->Bob and Bob->Alice followings
        currentUser.SetUser(alice);
        (await service.BlockAsync("bob", ct)).IsSuccess.Should().BeTrue();

        var bobProfileAsAlice = await service.GetProfileAsync("bob", ct);
        bobProfileAsAlice.IsSuccess.Should().BeTrue();
        bobProfileAsAlice.Value.IsBlocked.Should().BeTrue();
        bobProfileAsAlice.Value.IsBlockedBy.Should().BeFalse();
        bobProfileAsAlice.Value.IsFollowed.Should().BeFalse();
        bobProfileAsAlice.Value.Followers.Should().BeEmpty();
        bobProfileAsAlice.Value.Followings.Should().BeEmpty();
        bobProfileAsAlice.Value.Mutuals.Should().BeEmpty();

        // Bob views Alice's profile -> IsBlockedBy is true and follow is forbidden
        currentUser.SetUser(bob);
        var aliceProfileAfterBlock = await service.GetProfileAsync("alice", ct);
        aliceProfileAfterBlock.IsSuccess.Should().BeTrue();
        aliceProfileAfterBlock.Value.IsBlockedBy.Should().BeTrue();
        aliceProfileAfterBlock.Value.IsBlocked.Should().BeFalse();
        aliceProfileAfterBlock.Value.IsFollowed.Should().BeFalse();

        var followWhileBlocked = await service.FollowAsync("alice", ct);
        followWhileBlocked.IsFailure.Should().BeTrue();
        followWhileBlocked.Error!.Type.Should().Be(ErrorType.Forbidden);

        // Alice unblocks Bob and unfollows Charlie
        currentUser.SetUser(alice);
        (await service.UnblockAsync("bob", ct)).IsSuccess.Should().BeTrue();
        (await service.UnfollowAsync("charlie", ct)).IsSuccess.Should().BeTrue();

        var bobAfterUnblock = await service.GetProfileAsync("bob", ct);
        bobAfterUnblock.Value.IsBlocked.Should().BeFalse();

        var charlieAfterUnfollow = await service.GetProfileAsync("charlie", ct);
        charlieAfterUnfollow.Value.IsFollowed.Should().BeFalse();
    }

    [Fact]
    public async Task GetBlockedAsync_RespectsPaginationAndOrdering()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var scope = await TestDbContextFactory.CreateAsync(ct);

        var alice = await scope.SeedUserAsync("alice", ct: ct);
        var u1 = await scope.SeedUserAsync("blocked_one", ct: ct);
        var u2 = await scope.SeedUserAsync("blocked_two", ct: ct);
        var u3 = await scope.SeedUserAsync("blocked_three", ct: ct);

        var currentUser = new FakeCurrentUser();
        currentUser.SetUser(alice);
        var clock = new FixedTimeProvider(BaseTime);
        var service = CreateService(scope, currentUser, clock);

        await service.BlockAsync(u1.UserName, ct);
        clock.Advance(TimeSpan.FromMinutes(1));
        await service.BlockAsync(u2.UserName, ct);
        clock.Advance(TimeSpan.FromMinutes(1));
        await service.BlockAsync(u3.UserName, ct);

        var page0 = await service.GetBlockedAsync(page: 0, pageSize: 2, ct);
        page0.IsSuccess.Should().BeTrue();
        page0.Value.TotalCount.Should().Be(3);
        page0.Value.HasMore.Should().BeTrue();
        page0.Value.Items.Select(u => u.UserName).Should().Equal("blocked_three", "blocked_two");
        page0.Value.Items.Should().OnlyContain(u => u.IsBlocked);

        var page1 = await service.GetBlockedAsync(page: 1, pageSize: 2, ct);
        page1.IsSuccess.Should().BeTrue();
        page1.Value.TotalCount.Should().Be(3);
        page1.Value.HasMore.Should().BeFalse();
        page1.Value.Items.Select(u => u.UserName).Should().Equal("blocked_one");
    }

    [Fact]
    public async Task SearchAsync_WorksForAnonymousAndAuthenticatedCallers()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var scope = await TestDbContextFactory.CreateAsync(ct);

        var alice = await scope.SeedUserAsync("alice_lens", "Alice Photographer", ct: ct);
        var ben = await scope.SeedUserAsync("ben_frames", "Ben Studio", ct: ct);
        _ = await scope.SeedUserAsync("clara_light", "Clara Lens", ct: ct);

        var currentUser = new FakeCurrentUser();
        var service = CreateService(scope, currentUser);

        // Anonymous search matches both username ("alice_lens") and real name ("Clara Lens")
        currentUser.SetAnonymous();
        var anonResults = await service.SearchAsync("lens", page: 0, pageSize: 10, ct);
        anonResults.TotalCount.Should().Be(2);
        anonResults.Items.Select(u => u.UserName).Should().Equal("alice_lens", "clara_light");
        anonResults.Items.Should().OnlyContain(u => !u.IsFollowed && !u.IsBlocked);

        // Authenticated search includes relationship state
        currentUser.SetUser(ben);
        (await service.FollowAsync(alice.UserName, ct)).IsSuccess.Should().BeTrue();

        var authResults = await service.SearchAsync("lens", page: 0, pageSize: 10, ct);
        authResults.TotalCount.Should().Be(2);
        authResults.Items.Single(u => u.UserName == "alice_lens").IsFollowed.Should().BeTrue();
        authResults.Items.Single(u => u.UserName == "clara_light").IsFollowed.Should().BeFalse();
    }

    [Fact]
    public async Task UpdateThemeAsync_PersistsThemePreference()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var scope = await TestDbContextFactory.CreateAsync(ct);

        var alice = await scope.SeedUserAsync("alice_theme", ct: ct);
        var currentUser = new FakeCurrentUser();
        currentUser.SetUser(alice);
        var service = CreateService(scope, currentUser);

        var updateResult = await service.UpdateThemeAsync(
            new UpdateThemeRequest(ThemeMode.Dark, AccentColor.Warning),
            ct);

        updateResult.IsSuccess.Should().BeTrue();
        updateResult.Value.Mode.Should().Be(ThemeMode.Dark);
        updateResult.Value.Accent.Should().Be(AccentColor.Warning);

        // Verify persisted value is returned on subsequent read
        var currentTheme = await service.GetCurrentUserThemeAsync(ct);
        currentTheme.Mode.Should().Be(ThemeMode.Dark);
        currentTheme.Accent.Should().Be(AccentColor.Warning);
    }

    private static UserService CreateService(
        TestDbScope scope,
        ICurrentUser currentUser,
        TimeProvider? timeProvider = null)
    {
        return new UserService(
            scope.DbContext,
            currentUser,
            Substitute.For<IFileStorage>(),
            Substitute.For<IImageInspector>(),
            timeProvider ?? new FixedTimeProvider(BaseTime));
    }
}
