using System.ComponentModel.DataAnnotations;

namespace PhotoHub.Web.ViewModels.Manage;

public sealed class RemoveLoginViewModel
{
    [Required]
    public string LoginProvider { get; set; } = string.Empty;

    [Required]
    public string ProviderKey { get; set; } = string.Empty;
}
