using PhotoHub.Domain.Common;
using PhotoHub.Domain.Photos;

namespace PhotoHub.Domain.Users;

public sealed class User : AggregateRoot
{
    public const int MinUserNameLength = 3;
    public const int MaxUserNameLength = 64;

    private readonly List<Following> _followings = [];
    private readonly List<Following> _followers = [];
    private readonly List<UserBlock> _blockedUsers = [];
    private readonly List<UserBlock> _blockedByUsers = [];
    private readonly List<Bookmark> _bookmarks = [];
    private readonly List<Photo> _photos = [];

    private User()
    {
    }

    public string IdentityUserId { get; private set; } = null!;

    public string UserName { get; private set; } = null!;

    public UserProfile Profile { get; private set; } = UserProfile.Default;

    public ThemePreference Theme { get; private set; } = ThemePreference.Default;

    public bool IsPrivate { get; private set; }

    public DateTimeOffset CreatedAtUtc { get; private set; }

    public UserVerification? Verification { get; private set; }

    public IReadOnlyCollection<Following> Followings => _followings.AsReadOnly();

    public IReadOnlyCollection<Following> Followers => _followers.AsReadOnly();

    public IReadOnlyCollection<UserBlock> BlockedUsers => _blockedUsers.AsReadOnly();

    public IReadOnlyCollection<UserBlock> BlockedByUsers => _blockedByUsers.AsReadOnly();

    public IReadOnlyCollection<Bookmark> Bookmarks => _bookmarks.AsReadOnly();

    public IReadOnlyCollection<Photo> Photos => _photos.AsReadOnly();

    public static User Create(
        string identityUserId,
        string userName,
        DateTimeOffset createdAtUtc,
        UserProfile? profile = null)
    {
        var normalizedIdentityId = Guard.AgainstNullOrWhiteSpace(
            identityUserId,
            "user.empty_identity_id",
            "Identity user id is required.");

        var normalizedUserName = ValidateUserName(userName);

        return new User
        {
            IdentityUserId = normalizedIdentityId,
            UserName = normalizedUserName,
            Profile = profile ?? UserProfile.Default,
            Theme = ThemePreference.Default,
            IsPrivate = false,
            CreatedAtUtc = createdAtUtc,
        };
    }

    public void UpdateProfile(string? realName, string? about, string? website, Gender gender)
    {
        Profile = UserProfile.Create(realName, about, website, gender, Profile.AvatarFileName);
    }

    public void UpdateAvatar(string? avatarFileName)
    {
        Profile = Profile.WithAvatar(avatarFileName);
    }

    public void UpdateTheme(ThemeMode mode, AccentColor accent)
    {
        Theme = ThemePreference.Create(mode, accent);
    }

    public void SetPrivacy(bool isPrivate)
    {
        IsPrivate = isPrivate;
    }

    public void EnsureCanFollow(int targetUserId)
    {
        Guard.AgainstNonPositive(targetUserId, "user.invalid_id", "Target user id must be positive.");
        Guard.AgainstSameId(Id, targetUserId, "user.cannot_follow_self", "A user cannot follow themselves.");
    }

    public void EnsureCanBlock(int targetUserId)
    {
        Guard.AgainstNonPositive(targetUserId, "user.invalid_id", "Target user id must be positive.");
        Guard.AgainstSameId(Id, targetUserId, "user.cannot_block_self", "A user cannot block themselves.");
    }

    private static string ValidateUserName(string userName)
    {
        var trimmed = Guard.AgainstNullOrWhiteSpace(
            userName,
            "user.invalid_username",
            "Username is required.");

        Guard.AgainstLengthOutOfRange(
            trimmed,
            MinUserNameLength,
            MaxUserNameLength,
            "user.invalid_username",
            $"Username must be between {MinUserNameLength} and {MaxUserNameLength} characters.");

        foreach (var ch in trimmed)
        {
            if (!char.IsLetterOrDigit(ch) && ch is not ('_' or '.' or '-'))
            {
                throw new DomainException(
                    "user.invalid_username",
                    "Username may only contain letters, digits, underscores, dots, and hyphens.");
            }
        }

        return trimmed;
    }
}
