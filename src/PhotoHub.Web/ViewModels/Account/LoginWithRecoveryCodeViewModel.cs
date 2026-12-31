using System.ComponentModel.DataAnnotations;

namespace PhotoHub.Web.ViewModels.Account;

public sealed class LoginWithRecoveryCodeViewModel
{
    [Required]
    [DataType(DataType.Text)]
    [Display(Name = "Recovery code")]
    public string RecoveryCode { get; set; } = string.Empty;
}
