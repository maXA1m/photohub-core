using PhotoHub.Domain.Users;

namespace PhotoHub.Application.Common.Helpers;

internal static class MediaUrlHelper
{
    private const string DefaultFemaleAvatarUrl = "/images/defaults/def-female-logo.png";
    private const string DefaultMaleAvatarUrl = "/images/defaults/def-male-logo.png";

    public static string GetPhotoUrl(string ownerUserName, string fileName) =>
        $"/data/photos/{ownerUserName}/{fileName}";

    public static string GetAvatarUrl(string userName, string? avatarFileName, Gender gender)
    {
        if (!string.IsNullOrWhiteSpace(avatarFileName))
        {
            return $"/data/avatars/{userName}/{avatarFileName}";
        }

        return gender == Gender.Female ? DefaultFemaleAvatarUrl : DefaultMaleAvatarUrl;
    }
}
