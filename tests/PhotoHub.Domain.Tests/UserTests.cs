using System.Reflection;
using PhotoHub.Domain.Common;
using PhotoHub.Domain.Users;

namespace PhotoHub.Domain.Tests;

public sealed class UserTests
{
    private static readonly DateTimeOffset FixedUtcNow = new(2026, 6, 15, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Create_WithValidInputs_TrimsAndInitializesDefaults()
    {
        var user = User.Create("  identity-123  ", "  alice_lens.01-dev  ", FixedUtcNow);

        user.IdentityUserId.Should().Be("identity-123");
        user.UserName.Should().Be("alice_lens.01-dev");
        user.CreatedAtUtc.Should().Be(FixedUtcNow);
        user.IsPrivate.Should().BeFalse();
        user.Profile.Should().Be(UserProfile.Default);
        user.Theme.Should().Be(ThemePreference.Default);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_WithEmptyIdentityId_ThrowsDomainException(string identityId)
    {
        var act = () => User.Create(identityId, "valid_user", FixedUtcNow);

        act.Should().Throw<DomainException>()
            .Which.Code.Should().Be("user.empty_identity_id");
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("ab")]
    [InlineData("alice smith")]
    [InlineData("alice@lens")]
    [InlineData("alice/lens")]
    public void Create_WithInvalidUserName_ThrowsDomainException(string userName)
    {
        var act = () => User.Create("identity-1", userName, FixedUtcNow);

        act.Should().Throw<DomainException>()
            .Which.Code.Should().Be("user.invalid_username");
    }

    [Fact]
    public void Create_WithUserNameExceedingMaxLength_ThrowsDomainException()
    {
        var tooLong = new string('a', User.MaxUserNameLength + 1);

        var act = () => User.Create("identity-1", tooLong, FixedUtcNow);

        act.Should().Throw<DomainException>()
            .Which.Code.Should().Be("user.invalid_username");
    }

    [Fact]
    public void UpdateProfile_WithValidFields_NormalizesAndPreservesExistingAvatar()
    {
        var user = User.Create("identity-1", "alice", FixedUtcNow);
        user.UpdateAvatar("avatar-alice.jpg");

        user.UpdateProfile(
            "  Alice Doe  ",
            "  Street photographer  ",
            "  https://alice.example.com/portfolio  ",
            Gender.Female);

        user.Profile.RealName.Should().Be("Alice Doe");
        user.Profile.About.Should().Be("Street photographer");
        user.Profile.Website.Should().Be("https://alice.example.com/portfolio");
        user.Profile.Gender.Should().Be(Gender.Female);
        user.Profile.AvatarFileName.Should().Be("avatar-alice.jpg");
    }

    [Theory]
    [InlineData("javascript:alert(1)")]
    [InlineData("ftp://example.com/photos")]
    [InlineData("file:///etc/passwd")]
    [InlineData("/relative/path")]
    [InlineData("not a url")]
    public void UpdateProfile_WithInvalidWebsiteUri_ThrowsDomainException(string invalidWebsite)
    {
        var user = User.Create("identity-1", "alice", FixedUtcNow);

        var act = () => user.UpdateProfile("Alice", "Bio", invalidWebsite, Gender.Female);

        act.Should().Throw<DomainException>()
            .Which.Code.Should().Be("user.invalid_website");
    }

    [Fact]
    public void UpdateProfile_WithFieldsExceedingMaxLengths_ThrowsDomainException()
    {
        var user = User.Create("identity-1", "alice", FixedUtcNow);

        var actRealName = () => user.UpdateProfile(new string('r', UserProfile.MaxRealNameLength + 1), null, null, Gender.Unspecified);
        actRealName.Should().Throw<DomainException>().Which.Code.Should().Be("user.real_name_too_long");

        var actAbout = () => user.UpdateProfile(null, new string('a', UserProfile.MaxAboutLength + 1), null, Gender.Unspecified);
        actAbout.Should().Throw<DomainException>().Which.Code.Should().Be("user.about_too_long");

        var actWebsite = () => user.UpdateProfile(null, null, $"https://example.com/{new string('w', UserProfile.MaxWebsiteLength)}", Gender.Unspecified);
        actWebsite.Should().Throw<DomainException>().Which.Code.Should().Be("user.website_too_long");
    }

    [Fact]
    public void UpdateTheme_WithValidPreference_UpdatesTheme()
    {
        var user = User.Create("identity-1", "alice", FixedUtcNow);

        user.UpdateTheme(ThemeMode.Dark, AccentColor.Success);

        user.Theme.Mode.Should().Be(ThemeMode.Dark);
        user.Theme.Accent.Should().Be(AccentColor.Success);
    }

    [Fact]
    public void UpdateTheme_WithInvalidEnumValue_ThrowsDomainException()
    {
        var user = User.Create("identity-1", "alice", FixedUtcNow);

        var invalidMode = () => user.UpdateTheme((ThemeMode)999, AccentColor.Info);
        invalidMode.Should().Throw<DomainException>().Which.Code.Should().Be("user.invalid_theme_mode");

        var invalidAccent = () => user.UpdateTheme(ThemeMode.Light, (AccentColor)999);
        invalidAccent.Should().Throw<DomainException>().Which.Code.Should().Be("user.invalid_accent_color");
    }

    [Fact]
    public void EnsureCanFollow_WhenTargetingSelf_ThrowsDomainException()
    {
        var user = CreateUserWithId(42, "alice");

        var act = () => user.EnsureCanFollow(42);

        act.Should().Throw<DomainException>()
            .Which.Code.Should().Be("user.cannot_follow_self");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public void EnsureCanFollow_WhenTargetIdIsNonPositive_ThrowsDomainException(int targetId)
    {
        var user = CreateUserWithId(42, "alice");

        var act = () => user.EnsureCanFollow(targetId);

        act.Should().Throw<DomainException>()
            .Which.Code.Should().Be("user.invalid_id");
    }

    [Fact]
    public void EnsureCanFollow_WhenTargetingDifferentUser_DoesNotThrow()
    {
        var user = CreateUserWithId(42, "alice");

        var act = () => user.EnsureCanFollow(99);

        act.Should().NotThrow();
    }

    [Fact]
    public void EnsureCanBlock_WhenTargetingSelf_ThrowsDomainException()
    {
        var user = CreateUserWithId(42, "alice");

        var act = () => user.EnsureCanBlock(42);

        act.Should().Throw<DomainException>()
            .Which.Code.Should().Be("user.cannot_block_self");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void EnsureCanBlock_WhenTargetIdIsNonPositive_ThrowsDomainException(int targetId)
    {
        var user = CreateUserWithId(42, "alice");

        var act = () => user.EnsureCanBlock(targetId);

        act.Should().Throw<DomainException>()
            .Which.Code.Should().Be("user.invalid_id");
    }

    [Fact]
    public void FollowingAndUserBlockCreate_WithSameUserIds_ThrowDomainException()
    {
        var selfFollow = () => Following.Create(7, 7, FixedUtcNow);
        selfFollow.Should().Throw<DomainException>().Which.Code.Should().Be("user.cannot_follow_self");

        var selfBlock = () => UserBlock.Create(7, 7, FixedUtcNow);
        selfBlock.Should().Throw<DomainException>().Which.Code.Should().Be("user.cannot_block_self");
    }

    private static User CreateUserWithId(int id, string userName)
    {
        var user = User.Create($"identity-{id}", userName, FixedUtcNow);
        typeof(Entity)
            .GetProperty(nameof(Entity.Id), BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!
            .SetValue(user, id);
        return user;
    }
}
