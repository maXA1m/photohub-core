using System.Globalization;
using System.Text;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using PhotoHub.Application.Common.Interfaces;
using PhotoHub.Application.Users;
using PhotoHub.Infrastructure.Identity;
using PhotoHub.Web.Extensions;
using PhotoHub.Web.ViewModels.Manage;

namespace PhotoHub.Web.Controllers;

[Authorize]
[Route("[controller]/[action]")]
public sealed partial class ManageController : Controller
{
    private const long MaxAvatarUploadBytes = 2 * 1024 * 1024;
    private const string AuthenticatorIssuer = "PhotoHub";
    private const string RecoveryCodesTempDataKey = "RecoveryCodes";
    private const int RecoveryCodesCount = 10;
    private const int KeyGroupLength = 4;

    private static readonly CompositeFormat s_authenticatorUriFormat =
        CompositeFormat.Parse("otpauth://totp/{0}:{1}?secret={2}&issuer={0}&digits=6");

    private readonly UserManager<ApplicationUser> _userManager;
    private readonly SignInManager<ApplicationUser> _signInManager;
    private readonly IUserService _userService;
    private readonly ICurrentUser _currentUser;
    private readonly IEmailSender _emailSender;
    private readonly UrlEncoder _urlEncoder;
    private readonly ILogger<ManageController> _logger;

    public ManageController(
        UserManager<ApplicationUser> userManager,
        SignInManager<ApplicationUser> signInManager,
        IUserService userService,
        ICurrentUser currentUser,
        IEmailSender emailSender,
        UrlEncoder urlEncoder,
        ILogger<ManageController> logger)
    {
        _userManager = userManager;
        _signInManager = signInManager;
        _userService = userService;
        _currentUser = currentUser;
        _emailSender = emailSender;
        _urlEncoder = urlEncoder;
        _logger = logger;
    }

    [TempData]
    public string? StatusMessage { get; set; }

    [HttpGet]
    [HttpGet("/Manage")]
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        var identityUser = await _userManager.GetUserAsync(User);
        if (identityUser is null || string.IsNullOrWhiteSpace(_currentUser.UserName))
        {
            return await SignOutAndRedirectToLoginAsync();
        }

        var profileResult = await _userService.GetProfileAsync(_currentUser.UserName, ct);
        if (profileResult.IsFailure)
        {
            return await SignOutAndRedirectToLoginAsync();
        }

        var profile = profileResult.Value;
        var model = new IndexViewModel
        {
            Username = profile.UserName,
            AvatarUrl = profile.AvatarUrl,
            Email = identityUser.Email,
            IsEmailConfirmed = identityUser.EmailConfirmed,
            RealName = profile.RealName,
            About = profile.About,
            Website = profile.Website,
            Gender = profile.Gender,
            IsPrivate = profile.IsPrivate,
            StatusMessage = StatusMessage,
        };

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Index(IndexViewModel model, CancellationToken ct)
    {
        if (!ModelState.IsValid)
        {
            await PopulateReadOnlyProfileFieldsAsync(model, ct);
            return View(model);
        }

        var request = new UpdateProfileRequest(
            model.RealName,
            model.About,
            model.Website,
            model.Gender,
            model.IsPrivate);

        var result = await _userService.UpdateProfileAsync(request, ct);
        if (result.IsFailure)
        {
            ModelState.AddModelError(string.Empty, result.Error!.Message);
            await PopulateReadOnlyProfileFieldsAsync(model, ct);
            return View(model);
        }

        StatusMessage = "Your profile has been updated.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public IActionResult Bookmarks()
    {
        return View();
    }

    [HttpGet]
    public IActionResult Blocklist()
    {
        return View();
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(MaxAvatarUploadBytes)]
    public async Task<IActionResult> ChangeAvatar(IFormFile? avatar, CancellationToken ct)
    {
        if (avatar is null || avatar.Length == 0)
        {
            StatusMessage = "Error: Please select an image file to upload.";
            return RedirectToAction(nameof(Index));
        }

        await using var stream = avatar.OpenReadStream();
        var result = await _userService.UpdateAvatarAsync(stream, avatar.FileName, avatar.Length, ct);

        StatusMessage = result.IsSuccess
            ? "Your avatar has been updated."
            : $"Error: {result.Error!.Message}";

        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> ChangeTheme(CancellationToken ct)
    {
        var theme = await _userService.GetCurrentUserThemeAsync(ct);
        var model = new ChangeThemeViewModel
        {
            Mode = theme.Mode,
            Accent = theme.Accent,
            StatusMessage = StatusMessage,
        };

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ChangeTheme(ChangeThemeViewModel model, CancellationToken ct)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var result = await _userService.UpdateThemeAsync(new UpdateThemeRequest(model.Mode, model.Accent), ct);
        if (result.IsFailure)
        {
            ModelState.AddModelError(string.Empty, result.Error!.Message);
            return View(model);
        }

        ThemeCookieHelper.Write(Response, result.Value, Request.IsHttps);
        StatusMessage = "Your appearance settings have been updated.";
        return RedirectToAction(nameof(ChangeTheme));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SendVerificationEmail(CancellationToken ct)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null)
        {
            return await SignOutAndRedirectToLoginAsync();
        }

        if (string.IsNullOrWhiteSpace(user.Email))
        {
            StatusMessage = "Error: No email address is associated with your account.";
            return RedirectToAction(nameof(Index));
        }

        var code = await _userManager.GenerateEmailConfirmationTokenAsync(user);
        var callbackUrl = Url.EmailConfirmationLink(user.Id, code, Request.Scheme);
        await _emailSender.SendEmailConfirmationAsync(user.Email, callbackUrl, ct);

        StatusMessage = "Verification email sent. Please check your email.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> ChangePassword()
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null)
        {
            return await SignOutAndRedirectToLoginAsync();
        }

        var hasPassword = await _userManager.HasPasswordAsync(user);
        if (!hasPassword)
        {
            return RedirectToAction(nameof(SetPassword));
        }

        return View(new ChangePasswordViewModel { StatusMessage = StatusMessage });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ChangePassword(ChangePasswordViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var user = await _userManager.GetUserAsync(User);
        if (user is null)
        {
            return await SignOutAndRedirectToLoginAsync();
        }

        var changePasswordResult = await _userManager.ChangePasswordAsync(user, model.OldPassword, model.NewPassword);
        if (!changePasswordResult.Succeeded)
        {
            AddIdentityErrors(changePasswordResult);
            return View(model);
        }

        await _signInManager.RefreshSignInAsync(user);
        LogPasswordChanged(_logger, user.Id);
        StatusMessage = "Your password has been changed.";

        return RedirectToAction(nameof(ChangePassword));
    }

    [HttpGet]
    public async Task<IActionResult> SetPassword()
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null)
        {
            return await SignOutAndRedirectToLoginAsync();
        }

        var hasPassword = await _userManager.HasPasswordAsync(user);
        if (hasPassword)
        {
            return RedirectToAction(nameof(ChangePassword));
        }

        return View(new SetPasswordViewModel { StatusMessage = StatusMessage });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetPassword(SetPasswordViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var user = await _userManager.GetUserAsync(User);
        if (user is null)
        {
            return await SignOutAndRedirectToLoginAsync();
        }

        var addPasswordResult = await _userManager.AddPasswordAsync(user, model.NewPassword);
        if (!addPasswordResult.Succeeded)
        {
            AddIdentityErrors(addPasswordResult);
            return View(model);
        }

        await _signInManager.RefreshSignInAsync(user);
        StatusMessage = "Your password has been set.";

        return RedirectToAction(nameof(SetPassword));
    }

    [HttpGet]
    public async Task<IActionResult> ExternalLogins()
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null)
        {
            return await SignOutAndRedirectToLoginAsync();
        }

        var currentLogins = await _userManager.GetLoginsAsync(user);
        var otherLogins = (await _signInManager.GetExternalAuthenticationSchemesAsync())
            .Where(auth => currentLogins.All(ul => !string.Equals(auth.Name, ul.LoginProvider, StringComparison.Ordinal)))
            .ToList();

        var model = new ExternalLoginsViewModel
        {
            CurrentLogins = currentLogins,
            OtherLogins = otherLogins,
            ShowRemoveButton = await _userManager.HasPasswordAsync(user) || currentLogins.Count > 1,
            StatusMessage = StatusMessage,
        };

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RemoveLogin(RemoveLoginViewModel model)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null)
        {
            return await SignOutAndRedirectToLoginAsync();
        }

        var result = await _userManager.RemoveLoginAsync(user, model.LoginProvider, model.ProviderKey);
        if (!result.Succeeded)
        {
            StatusMessage = "Error: The external login was not removed.";
            return RedirectToAction(nameof(ExternalLogins));
        }

        await _signInManager.RefreshSignInAsync(user);
        StatusMessage = "The external login was removed.";
        return RedirectToAction(nameof(ExternalLogins));
    }

    [HttpGet]
    public async Task<IActionResult> TwoFactorAuthentication()
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null)
        {
            return await SignOutAndRedirectToLoginAsync();
        }

        var model = new TwoFactorAuthenticationViewModel
        {
            HasAuthenticator = await _userManager.GetAuthenticatorKeyAsync(user) is not null,
            Is2faEnabled = user.TwoFactorEnabled,
            RecoveryCodesLeft = await _userManager.CountRecoveryCodesAsync(user),
            StatusMessage = StatusMessage,
        };

        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> Disable2faWarning()
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null)
        {
            return await SignOutAndRedirectToLoginAsync();
        }

        if (!user.TwoFactorEnabled)
        {
            StatusMessage = "Error: Cannot disable 2FA because it is not currently enabled.";
            return RedirectToAction(nameof(TwoFactorAuthentication));
        }

        return View(nameof(Disable2fa));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Disable2fa()
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null)
        {
            return await SignOutAndRedirectToLoginAsync();
        }

        var disable2faResult = await _userManager.SetTwoFactorEnabledAsync(user, false);
        if (!disable2faResult.Succeeded)
        {
            StatusMessage = "Error: Unexpected error occurred disabling 2FA.";
            return RedirectToAction(nameof(TwoFactorAuthentication));
        }

        LogDisabled2fa(_logger, user.Id);
        StatusMessage = "2FA has been disabled.";
        return RedirectToAction(nameof(TwoFactorAuthentication));
    }

    [HttpGet]
    public async Task<IActionResult> EnableAuthenticator()
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null)
        {
            return await SignOutAndRedirectToLoginAsync();
        }

        var model = new EnableAuthenticatorViewModel();
        await LoadSharedKeyAndQrCodeUriAsync(user, model);

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EnableAuthenticator(EnableAuthenticatorViewModel model)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null)
        {
            return await SignOutAndRedirectToLoginAsync();
        }

        if (!ModelState.IsValid)
        {
            await LoadSharedKeyAndQrCodeUriAsync(user, model);
            return View(model);
        }

        var verificationCode = model.Code
            .Replace(" ", string.Empty, StringComparison.Ordinal)
            .Replace("-", string.Empty, StringComparison.Ordinal);

        var is2faTokenValid = await _userManager.VerifyTwoFactorTokenAsync(
            user,
            _userManager.Options.Tokens.AuthenticatorTokenProvider,
            verificationCode);

        if (!is2faTokenValid)
        {
            ModelState.AddModelError(nameof(model.Code), "Verification code is invalid.");
            await LoadSharedKeyAndQrCodeUriAsync(user, model);
            return View(model);
        }

        await _userManager.SetTwoFactorEnabledAsync(user, true);
        LogEnabled2fa(_logger, user.Id);

        var recoveryCodes = await _userManager.GenerateNewTwoFactorRecoveryCodesAsync(user, RecoveryCodesCount);
        TempData[RecoveryCodesTempDataKey] = recoveryCodes?.ToArray() ?? [];

        return RedirectToAction(nameof(ShowRecoveryCodes));
    }

    [HttpGet]
    public IActionResult ShowRecoveryCodes()
    {
        if (TempData[RecoveryCodesTempDataKey] is not string[] recoveryCodes || recoveryCodes.Length == 0)
        {
            return RedirectToAction(nameof(TwoFactorAuthentication));
        }

        return View(new ShowRecoveryCodesViewModel { RecoveryCodes = recoveryCodes });
    }

    [HttpGet]
    public IActionResult ResetAuthenticatorWarning()
    {
        return View(nameof(ResetAuthenticator));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ResetAuthenticator()
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null)
        {
            return await SignOutAndRedirectToLoginAsync();
        }

        await _userManager.SetTwoFactorEnabledAsync(user, false);
        await _userManager.ResetAuthenticatorKeyAsync(user);
        LogResetAuthenticator(_logger, user.Id);
        await _signInManager.RefreshSignInAsync(user);

        return RedirectToAction(nameof(EnableAuthenticator));
    }

    [HttpGet]
    public async Task<IActionResult> GenerateRecoveryCodesWarning()
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null)
        {
            return await SignOutAndRedirectToLoginAsync();
        }

        if (!user.TwoFactorEnabled)
        {
            StatusMessage = "Error: Cannot generate recovery codes because 2FA is not enabled.";
            return RedirectToAction(nameof(TwoFactorAuthentication));
        }

        return View(nameof(GenerateRecoveryCodes));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> GenerateRecoveryCodes()
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null)
        {
            return await SignOutAndRedirectToLoginAsync();
        }

        if (!user.TwoFactorEnabled)
        {
            StatusMessage = "Error: Cannot generate recovery codes because 2FA is not enabled.";
            return RedirectToAction(nameof(TwoFactorAuthentication));
        }

        var recoveryCodes = await _userManager.GenerateNewTwoFactorRecoveryCodesAsync(user, RecoveryCodesCount);
        LogGeneratedRecoveryCodes(_logger, user.Id);

        var model = new ShowRecoveryCodesViewModel
        {
            RecoveryCodes = recoveryCodes?.ToArray() ?? [],
        };

        return View(nameof(ShowRecoveryCodes), model);
    }

    private async Task<IActionResult> SignOutAndRedirectToLoginAsync()
    {
        await _signInManager.SignOutAsync();
        return RedirectToAction(nameof(AccountController.Login), "Account");
    }

    private async Task PopulateReadOnlyProfileFieldsAsync(IndexViewModel model, CancellationToken ct)
    {
        var identityUser = await _userManager.GetUserAsync(User);
        if (identityUser is not null)
        {
            model.Email = identityUser.Email;
            model.IsEmailConfirmed = identityUser.EmailConfirmed;
        }

        var currentUser = await _userService.GetCurrentUserAsync(ct);
        if (currentUser is not null)
        {
            model.Username = currentUser.UserName;
            model.AvatarUrl = currentUser.AvatarUrl;
        }
    }

    private void AddIdentityErrors(IdentityResult result)
    {
        foreach (var error in result.Errors)
        {
            ModelState.AddModelError(string.Empty, error.Description);
        }
    }

    private async Task LoadSharedKeyAndQrCodeUriAsync(ApplicationUser user, EnableAuthenticatorViewModel model)
    {
        var unformattedKey = await _userManager.GetAuthenticatorKeyAsync(user);
        if (string.IsNullOrEmpty(unformattedKey))
        {
            await _userManager.ResetAuthenticatorKeyAsync(user);
            unformattedKey = await _userManager.GetAuthenticatorKeyAsync(user);
        }

        var key = unformattedKey ?? string.Empty;
        model.SharedKey = FormatKey(key);
        model.AuthenticatorUri = GenerateQrCodeUri(user.Email ?? user.UserName ?? string.Empty, key);
    }

    private static string FormatKey(string unformattedKey)
    {
        var result = new StringBuilder();
        var currentPosition = 0;

        while (currentPosition + KeyGroupLength < unformattedKey.Length)
        {
            result.Append(unformattedKey.AsSpan(currentPosition, KeyGroupLength)).Append(' ');
            currentPosition += KeyGroupLength;
        }

        if (currentPosition < unformattedKey.Length)
        {
            result.Append(unformattedKey.AsSpan(currentPosition));
        }

        return result.ToString().ToLowerInvariant();
    }

    private string GenerateQrCodeUri(string email, string unformattedKey)
    {
        return string.Format(
            CultureInfo.InvariantCulture,
            s_authenticatorUriFormat,
            _urlEncoder.Encode(AuthenticatorIssuer),
            _urlEncoder.Encode(email),
            unformattedKey);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "User {UserId} changed their password.")]
    private static partial void LogPasswordChanged(ILogger logger, string userId);

    [LoggerMessage(Level = LogLevel.Information, Message = "User {UserId} disabled 2FA.")]
    private static partial void LogDisabled2fa(ILogger logger, string userId);

    [LoggerMessage(Level = LogLevel.Information, Message = "User {UserId} enabled 2FA with an authenticator app.")]
    private static partial void LogEnabled2fa(ILogger logger, string userId);

    [LoggerMessage(Level = LogLevel.Information, Message = "User {UserId} reset their authenticator app key.")]
    private static partial void LogResetAuthenticator(ILogger logger, string userId);

    [LoggerMessage(Level = LogLevel.Information, Message = "User {UserId} generated new 2FA recovery codes.")]
    private static partial void LogGeneratedRecoveryCodes(ILogger logger, string userId);
}
