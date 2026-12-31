using System.ComponentModel.DataAnnotations;
using PhotoHub.Domain.Users;

namespace PhotoHub.Web.ViewModels.Account;

public sealed class RegisterViewModel
{
    private const int MinPasswordLength = 8;
    private const int MaxPasswordLength = 100;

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

    [Required]
    [StringLength(
        MaxPasswordLength,
        ErrorMessage = "The {0} must be at least {2} and at max {1} characters long.",
        MinimumLength = MinPasswordLength)]
    [DataType(DataType.Password)]
    [Display(Name = "Password")]
    public string Password { get; set; } = string.Empty;

    [Required]
    [DataType(DataType.Password)]
    [Display(Name = "Confirm password")]
    [Compare(nameof(Password), ErrorMessage = "The password and confirmation password do not match.")]
    public string ConfirmPassword { get; set; } = string.Empty;
}
