using System.ComponentModel.DataAnnotations;

namespace PhotoHub.Web.ViewModels.Manage;

public sealed class ChangePasswordViewModel
{
    private const int MinPasswordLength = 8;
    private const int MaxPasswordLength = 100;

    [Required]
    [DataType(DataType.Password)]
    [Display(Name = "Current password")]
    public string OldPassword { get; set; } = string.Empty;

    [Required]
    [StringLength(
        MaxPasswordLength,
        ErrorMessage = "The {0} must be at least {2} and at max {1} characters long.",
        MinimumLength = MinPasswordLength)]
    [DataType(DataType.Password)]
    [Display(Name = "New password")]
    public string NewPassword { get; set; } = string.Empty;

    [Required]
    [DataType(DataType.Password)]
    [Display(Name = "Confirm new password")]
    [Compare(nameof(NewPassword), ErrorMessage = "The new password and confirmation password do not match.")]
    public string ConfirmPassword { get; set; } = string.Empty;

    public string? StatusMessage { get; set; }
}
