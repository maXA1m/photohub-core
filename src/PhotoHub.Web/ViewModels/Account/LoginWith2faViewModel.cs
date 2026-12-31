using System.ComponentModel.DataAnnotations;

namespace PhotoHub.Web.ViewModels.Account;

public sealed class LoginWith2faViewModel
{
    private const int MinCodeLength = 6;
    private const int MaxCodeLength = 7;

    [Required]
    [StringLength(
        MaxCodeLength,
        ErrorMessage = "The {0} must be at least {2} and at max {1} characters long.",
        MinimumLength = MinCodeLength)]
    [DataType(DataType.Text)]
    [Display(Name = "Authenticator code")]
    public string TwoFactorCode { get; set; } = string.Empty;

    [Display(Name = "Remember this machine")]
    public bool RememberMachine { get; set; }

    public bool RememberMe { get; set; }
}
