using System.ComponentModel.DataAnnotations;
using PhotoHub.Domain.Users;

namespace PhotoHub.Web.ViewModels.Account;

public sealed class ExternalLoginViewModel
{
    [Required]
    [StringLength(
        User.MaxUserNameLength,
        ErrorMessage = "The {0} must be at least {2} and at max {1} characters long.",
        MinimumLength = User.MinUserNameLength)]
    [Display(Name = "Username")]
    public string UserName { get; set; } = string.Empty;

    [Required]
    [EmailAddress]
    [Display(Name = "Email")]
    public string Email { get; set; } = string.Empty;
}
