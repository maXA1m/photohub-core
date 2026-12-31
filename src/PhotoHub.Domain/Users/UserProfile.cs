using PhotoHub.Domain.Common;

namespace PhotoHub.Domain.Users;

public sealed record UserProfile(
    string? RealName,
    string? About,
    string? Website,
    Gender Gender,
    string? AvatarFileName)
{
    public const int MaxRealNameLength = 100;
    public const int MaxAboutLength = 500;
    public const int MaxWebsiteLength = 250;
    public const int MaxAvatarFileNameLength = 260;

    private UserProfile()
        : this(null, null, null, Gender.Unspecified, null)
    {
    }

    public static UserProfile Default { get; } = new(null, null, null, Gender.Unspecified, null);

    public static UserProfile Create(
        string? realName,
        string? about,
        string? website,
        Gender gender,
        string? avatarFileName = null)
    {
        var normalizedRealName = Guard.NormalizeOptional(
            realName,
            MaxRealNameLength,
            "user.real_name_too_long",
            $"Real name must not exceed {MaxRealNameLength} characters.");

        var normalizedAbout = Guard.NormalizeOptional(
            about,
            MaxAboutLength,
            "user.about_too_long",
            $"About text must not exceed {MaxAboutLength} characters.");

        var normalizedWebsite = Guard.NormalizeOptional(
            website,
            MaxWebsiteLength,
            "user.website_too_long",
            $"Website URL must not exceed {MaxWebsiteLength} characters.");

        if (normalizedWebsite is not null)
        {
            if (!Uri.TryCreate(normalizedWebsite, UriKind.Absolute, out var uri) ||
                (!string.Equals(uri.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase) &&
                 !string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase)))
            {
                throw new DomainException("user.invalid_website", "Website must be a valid absolute http or https URL.");
            }
        }

        Guard.AgainstInvalidEnum(gender, "user.invalid_gender", "Gender value is invalid.");

        var normalizedAvatar = Guard.NormalizeOptional(
            avatarFileName,
            MaxAvatarFileNameLength,
            "user.avatar_file_name_too_long",
            $"Avatar file name must not exceed {MaxAvatarFileNameLength} characters.");

        return new UserProfile(
            normalizedRealName,
            normalizedAbout,
            normalizedWebsite,
            gender,
            normalizedAvatar);
    }

    public UserProfile WithAvatar(string? avatarFileName)
    {
        var normalizedAvatar = Guard.NormalizeOptional(
            avatarFileName,
            MaxAvatarFileNameLength,
            "user.avatar_file_name_too_long",
            $"Avatar file name must not exceed {MaxAvatarFileNameLength} characters.");

        return this with { AvatarFileName = normalizedAvatar };
    }
}
