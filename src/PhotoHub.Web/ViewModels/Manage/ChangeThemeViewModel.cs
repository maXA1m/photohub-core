using System.ComponentModel.DataAnnotations;
using PhotoHub.Domain.Users;

namespace PhotoHub.Web.ViewModels.Manage;

public sealed class ChangeThemeViewModel
{
    [Display(Name = "Theme mode")]
    public ThemeMode Mode { get; set; } = ThemeMode.System;

    [Display(Name = "Accent color")]
    public AccentColor Accent { get; set; } = AccentColor.Info;

    public string? StatusMessage { get; set; }
}
