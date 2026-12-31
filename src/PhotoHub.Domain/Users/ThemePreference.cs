using PhotoHub.Domain.Common;

namespace PhotoHub.Domain.Users;

public sealed record ThemePreference(ThemeMode Mode, AccentColor Accent)
{
    private ThemePreference()
        : this(ThemeMode.System, AccentColor.Info)
    {
    }

    public static ThemePreference Default { get; } = new(ThemeMode.System, AccentColor.Info);

    public static ThemePreference Create(ThemeMode mode, AccentColor accent)
    {
        Guard.AgainstInvalidEnum(mode, "user.invalid_theme_mode", "Theme mode is invalid.");
        Guard.AgainstInvalidEnum(accent, "user.invalid_accent_color", "Accent color is invalid.");

        return new ThemePreference(mode, accent);
    }
}
