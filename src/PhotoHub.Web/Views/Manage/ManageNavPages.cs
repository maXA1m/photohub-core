using Microsoft.AspNetCore.Mvc.Rendering;

namespace PhotoHub.Web.Views.Manage;

public static class ManageNavPages
{
    public const string ActivePageKey = "ActivePage";

    public const string Index = "Index";
    public const string Bookmarks = "Bookmarks";
    public const string Blocklist = "Blocklist";
    public const string ChangeTheme = "ChangeTheme";
    public const string ChangePassword = "ChangePassword";
    public const string ExternalLogins = "ExternalLogins";
    public const string TwoFactorAuthentication = "TwoFactorAuthentication";

    public static string? IndexNavClass(ViewContext viewContext) => PageNavClass(viewContext, Index);

    public static string? BookmarksNavClass(ViewContext viewContext) => PageNavClass(viewContext, Bookmarks);

    public static string? BlocklistNavClass(ViewContext viewContext) => PageNavClass(viewContext, Blocklist);

    public static string? ChangeThemeNavClass(ViewContext viewContext) => PageNavClass(viewContext, ChangeTheme);

    public static string? ChangePasswordNavClass(ViewContext viewContext) => PageNavClass(viewContext, ChangePassword);

    public static string? ExternalLoginsNavClass(ViewContext viewContext) => PageNavClass(viewContext, ExternalLogins);

    public static string? TwoFactorAuthenticationNavClass(ViewContext viewContext) => PageNavClass(viewContext, TwoFactorAuthentication);

    public static string? PageNavClass(ViewContext viewContext, string page)
    {
        ArgumentNullException.ThrowIfNull(viewContext);
        ArgumentNullException.ThrowIfNull(page);

        var activePage = viewContext.ViewData[ActivePageKey] as string
            ?? viewContext.RouteData.Values["action"]?.ToString();

        return string.Equals(activePage, page, StringComparison.OrdinalIgnoreCase)
            ? "is-active"
            : null;
    }
}
