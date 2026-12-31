namespace PhotoHub.Web.ViewModels.Manage;

public sealed class TwoFactorAuthenticationViewModel
{
    public bool HasAuthenticator { get; set; }

    public int RecoveryCodesLeft { get; set; }

    public bool Is2faEnabled { get; set; }

    public string? StatusMessage { get; set; }
}
