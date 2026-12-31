using System.ComponentModel.DataAnnotations;
using PhotoHub.Domain.Users;

namespace PhotoHub.Web.ViewModels.Manage;

public sealed class IndexViewModel
{
    public string? Username { get; set; }

    public string? AvatarUrl { get; set; }

    public string? Email { get; set; }

    public bool IsEmailConfirmed { get; set; }

    [StringLength(UserProfile.MaxRealNameLength)]
    [Display(Name = "Real name")]
    public string? RealName { get; set; }

    [StringLength(UserProfile.MaxAboutLength)]
    [Display(Name = "About")]
    public string? About { get; set; }

    [Display(Name = "Gender")]
    public Gender Gender { get; set; }

    [Url]
    [StringLength(UserProfile.MaxWebsiteLength)]
    [Display(Name = "Website")]
    public string? Website { get; set; }

    [Display(Name = "Private account")]
    public bool IsPrivate { get; set; }

    public string? StatusMessage { get; set; }
}
