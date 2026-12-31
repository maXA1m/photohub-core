using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace PhotoHub.Web.ViewModels.Manage;

public sealed class EnableAuthenticatorViewModel
{
    private const int MinCodeLength = 6;
    private const int MaxCodeLength = 7;

    [Required]
    [StringLength(
        MaxCodeLength,
        ErrorMessage = "The {0} must be at least {2} and at max {1} characters long.",
        MinimumLength = MinCodeLength)]
    [DataType(DataType.Text)]
    [Display(Name = "Verification code")]
    public string Code { get; set; } = string.Empty;

    [BindNever]
    public string? SharedKey { get; set; }

    [BindNever]
    public string? AuthenticatorUri { get; set; }
}
