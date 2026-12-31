using PhotoHub.Application.Users;
using PhotoHub.Domain.Users;

namespace PhotoHub.Web.Extensions;

public static class ThemeCookieHelper
{
    public const string CookieName = "photohub_theme";

    private const int CookieLifetimeDays = 365;

    public static void Write(HttpResponse response, ThemePreferenceDto theme, bool isHttps)
    {
        ArgumentNullException.ThrowIfNull(response);
        ArgumentNullException.ThrowIfNull(theme);

        var value = $"{theme.Mode.ToString().ToLowerInvariant()}:{theme.Accent.ToString().ToLowerInvariant()}";

        response.Cookies.Append(
            CookieName,
            value,
            new CookieOptions
            {
                HttpOnly = true,
                IsEssential = true,
                SameSite = SameSiteMode.Lax,
                Secure = isHttps,
                Expires = DateTimeOffset.UtcNow.AddDays(CookieLifetimeDays),
            });
    }

    public static ThemePreferenceDto ReadOrDefault(HttpRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!request.Cookies.TryGetValue(CookieName, out var raw) || string.IsNullOrWhiteSpace(raw))
        {
            return new ThemePreferenceDto(ThemePreference.Default.Mode, ThemePreference.Default.Accent);
        }

        var parts = raw.Split(':', StringSplitOptions.TrimEntries);
        if (parts.Length != 2 ||
            !Enum.TryParse<ThemeMode>(parts[0], ignoreCase: true, out var mode) ||
            !Enum.TryParse<AccentColor>(parts[1], ignoreCase: true, out var accent))
        {
            return new ThemePreferenceDto(ThemePreference.Default.Mode, ThemePreference.Default.Accent);
        }

        return new ThemePreferenceDto(mode, accent);
    }
}
