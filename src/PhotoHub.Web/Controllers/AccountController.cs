using System.Security.Claims;
using System.Text;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using PhotoHub.Application.Auth;
using PhotoHub.Application.Common.Interfaces;
using PhotoHub.Infrastructure.Identity;
using PhotoHub.Web.Extensions;
using PhotoHub.Web.ViewModels.Account;

namespace PhotoHub.Web.Controllers;

[Authorize]
[Route("[controller]/[action]")]
public sealed partial class AccountController : Controller
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly SignInManager<ApplicationUser> _signInManager;
    private readonly IAccountRegistrationService _registrationService;
    private readonly IEmailSender _emailSender;
    private readonly ILogger<AccountController> _logger;

    public AccountController(
        UserManager<ApplicationUser> userManager,
        SignInManager<ApplicationUser> signInManager,
        IAccountRegistrationService registrationService,
        IEmailSender emailSender,
        ILogger<AccountController> logger)
    {
        _userManager = userManager;
        _signInManager = signInManager;
        _registrationService = registrationService;
        _emailSender = emailSender;
        _logger = logger;
    }

    [TempData]
    public string? ErrorMessage { get; set; }

    [HttpGet]
    [AllowAnonymous]
    public async Task<IActionResult> Login(string? returnUrl = null)
    {
        await HttpContext.SignOutAsync(IdentityConstants.ExternalScheme);

        ViewData["ReturnUrl"] = returnUrl;
        return View(new LoginViewModel());
    }

    [HttpPost]
    [AllowAnonymous]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginViewModel model, string? returnUrl = null)
    {
        ViewData["ReturnUrl"] = returnUrl;
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var identifier = model.UserName.Trim();
        var signInUserName = identifier;

        if (identifier.Contains('@', StringComparison.Ordinal))
        {
            var userByEmail = await _userManager.FindByEmailAsync(identifier);
            if (userByEmail?.UserName is not null)
            {
                signInUserName = userByEmail.UserName;
            }
        }

        var result = await _signInManager.PasswordSignInAsync(
            signInUserName,
            model.Password,
            model.RememberMe,
            lockoutOnFailure: true);

        if (result.Succeeded)
        {
            LogUserLoggedIn(_logger, signInUserName);
            return RedirectToLocal(returnUrl);
        }

        if (result.RequiresTwoFactor)
        {
            return RedirectToAction(nameof(LoginWith2fa), new { returnUrl, model.RememberMe });
        }

        if (result.IsLockedOut)
        {
            LogUserLockedOut(_logger, model.UserName);
            return RedirectToAction(nameof(Lockout));
        }

        ModelState.AddModelError(string.Empty, "Invalid login attempt.");
        return View(model);
    }

    [HttpGet]
    [AllowAnonymous]
    public async Task<IActionResult> LoginWith2fa(bool rememberMe, string? returnUrl = null)
    {
        var user = await _signInManager.GetTwoFactorAuthenticationUserAsync();
        if (user is null)
        {
            ErrorMessage = "Two-factor authentication session has expired. Please sign in again.";
            return RedirectToAction(nameof(Login), new { returnUrl });
        }

        ViewData["ReturnUrl"] = returnUrl;
        return View(new LoginWith2faViewModel { RememberMe = rememberMe });
    }

    [HttpPost]
    [AllowAnonymous]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> LoginWith2fa(
        LoginWith2faViewModel model,
        bool rememberMe,
        string? returnUrl = null)
    {
        ViewData["ReturnUrl"] = returnUrl;
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var user = await _signInManager.GetTwoFactorAuthenticationUserAsync();
        if (user is null)
        {
            ErrorMessage = "Two-factor authentication session has expired. Please sign in again.";
            return RedirectToAction(nameof(Login), new { returnUrl });
        }

        var authenticatorCode = model.TwoFactorCode
            .Replace(" ", string.Empty, StringComparison.Ordinal)
            .Replace("-", string.Empty, StringComparison.Ordinal);

        var result = await _signInManager.TwoFactorAuthenticatorSignInAsync(
            authenticatorCode,
            rememberMe,
            model.RememberMachine);

        if (result.Succeeded)
        {
            LogUserLoggedInWith2fa(_logger, user.Id);
            return RedirectToLocal(returnUrl);
        }

        if (result.IsLockedOut)
        {
            LogUserLockedOut(_logger, user.Id);
            return RedirectToAction(nameof(Lockout));
        }

        LogInvalidAuthenticatorCode(_logger, user.Id);
        ModelState.AddModelError(string.Empty, "Invalid authenticator code.");
        return View(model);
    }

    [HttpGet]
    [AllowAnonymous]
    public async Task<IActionResult> LoginWithRecoveryCode(string? returnUrl = null)
    {
        var user = await _signInManager.GetTwoFactorAuthenticationUserAsync();
        if (user is null)
        {
            ErrorMessage = "Two-factor authentication session has expired. Please sign in again.";
            return RedirectToAction(nameof(Login), new { returnUrl });
        }

        ViewData["ReturnUrl"] = returnUrl;
        return View(new LoginWithRecoveryCodeViewModel());
    }

    [HttpPost]
    [AllowAnonymous]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> LoginWithRecoveryCode(
        LoginWithRecoveryCodeViewModel model,
        string? returnUrl = null)
    {
        ViewData["ReturnUrl"] = returnUrl;
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var user = await _signInManager.GetTwoFactorAuthenticationUserAsync();
        if (user is null)
        {
            ErrorMessage = "Two-factor authentication session has expired. Please sign in again.";
            return RedirectToAction(nameof(Login), new { returnUrl });
        }

        var recoveryCode = model.RecoveryCode.Replace(" ", string.Empty, StringComparison.Ordinal);
        var result = await _signInManager.TwoFactorRecoveryCodeSignInAsync(recoveryCode);

        if (result.Succeeded)
        {
            LogUserLoggedInWithRecoveryCode(_logger, user.Id);
            return RedirectToLocal(returnUrl);
        }

        if (result.IsLockedOut)
        {
            LogUserLockedOut(_logger, user.Id);
            return RedirectToAction(nameof(Lockout));
        }

        LogInvalidRecoveryCode(_logger, user.Id);
        ModelState.AddModelError(string.Empty, "Invalid recovery code entered.");
        return View(model);
    }

    [HttpGet]
    [AllowAnonymous]
    public IActionResult Lockout()
    {
        return View();
    }

    [HttpGet]
    [AllowAnonymous]
    public IActionResult Register(string? returnUrl = null)
    {
        ViewData["ReturnUrl"] = returnUrl;
        return View(new RegisterViewModel());
    }

    [HttpPost]
    [AllowAnonymous]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Register(
        RegisterViewModel model,
        string? returnUrl = null,
        CancellationToken ct = default)
    {
        ViewData["ReturnUrl"] = returnUrl;
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var registrationResult = await _registrationService.RegisterWithPasswordAsync(
            model.UserName,
            model.Email,
            model.Password,
            ct);

        if (registrationResult.IsFailure)
        {
            ModelState.AddModelError(string.Empty, registrationResult.Error!.Message);
            return View(model);
        }

        var identityUser = await _userManager.FindByIdAsync(registrationResult.Value);
        if (identityUser is null)
        {
            ModelState.AddModelError(string.Empty, "Unable to sign in newly registered user.");
            return View(model);
        }

        LogUserRegistered(_logger, identityUser.Id);
        await _signInManager.SignInAsync(identityUser, isPersistent: false);

        return RedirectToLocal(returnUrl);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await _signInManager.SignOutAsync();
        LogUserLoggedOut(_logger);
        return RedirectToAction(nameof(HomeController.Index), "Home");
    }

    [HttpPost]
    [AllowAnonymous]
    [ValidateAntiForgeryToken]
    public IActionResult ExternalLogin(string provider, string? returnUrl = null)
    {
        var redirectUrl = Url.Action(nameof(ExternalLoginCallback), "Account", new { returnUrl });
        var properties = _signInManager.ConfigureExternalAuthenticationProperties(provider, redirectUrl);
        return Challenge(properties, provider);
    }

    [HttpGet]
    [AllowAnonymous]
    public async Task<IActionResult> ExternalLoginCallback(string? returnUrl = null, string? remoteError = null)
    {
        if (!string.IsNullOrEmpty(remoteError))
        {
            ErrorMessage = $"Error from external provider: {remoteError}";
            return RedirectToAction(nameof(Login));
        }

        var info = await _signInManager.GetExternalLoginInfoAsync();
        if (info is null)
        {
            return RedirectToAction(nameof(Login));
        }

        var result = await _signInManager.ExternalLoginSignInAsync(
            info.LoginProvider,
            info.ProviderKey,
            isPersistent: false,
            bypassTwoFactor: true);

        if (result.Succeeded)
        {
            LogUserLoggedInExternal(_logger, info.LoginProvider);
            return RedirectToLocal(returnUrl);
        }

        if (result.IsLockedOut)
        {
            return RedirectToAction(nameof(Lockout));
        }

        ViewData["ReturnUrl"] = returnUrl;
        ViewData["LoginProvider"] = info.LoginProvider;
        var email = info.Principal.FindFirstValue(ClaimTypes.Email) ?? string.Empty;
        var suggestedUserName = DeriveUserNameFromEmail(email);

        return View(
            nameof(ExternalLogin),
            new ExternalLoginViewModel
            {
                Email = email,
                UserName = suggestedUserName,
            });
    }

    [HttpPost]
    [AllowAnonymous]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ExternalLoginConfirmation(
        ExternalLoginViewModel model,
        string? returnUrl = null,
        CancellationToken ct = default)
    {
        ViewData["ReturnUrl"] = returnUrl;

        var info = await _signInManager.GetExternalLoginInfoAsync();
        if (info is null)
        {
            ErrorMessage = "Error loading external login information during confirmation.";
            return RedirectToAction(nameof(Login));
        }

        ViewData["LoginProvider"] = info.LoginProvider;

        if (!ModelState.IsValid)
        {
            return View(nameof(ExternalLogin), model);
        }

        var registrationResult = await _registrationService.RegisterExternalAsync(
            model.UserName,
            model.Email,
            info.LoginProvider,
            info.ProviderKey,
            info.ProviderDisplayName,
            ct);

        if (registrationResult.IsFailure)
        {
            ModelState.AddModelError(string.Empty, registrationResult.Error!.Message);
            return View(nameof(ExternalLogin), model);
        }

        var identityUser = await _userManager.FindByIdAsync(registrationResult.Value);
        if (identityUser is null)
        {
            ModelState.AddModelError(string.Empty, "Unable to sign in newly registered external user.");
            return View(nameof(ExternalLogin), model);
        }

        await _signInManager.SignInAsync(identityUser, isPersistent: false);
        LogUserCreatedExternal(_logger, info.LoginProvider);
        return RedirectToLocal(returnUrl);
    }

    [HttpGet]
    [AllowAnonymous]
    public async Task<IActionResult> ConfirmEmail(string? userId, string? code)
    {
        if (string.IsNullOrWhiteSpace(userId) || string.IsNullOrWhiteSpace(code))
        {
            return RedirectToAction(nameof(HomeController.Index), "Home");
        }

        var user = await _userManager.FindByIdAsync(userId);
        if (user is null)
        {
            return NotFound();
        }

        var result = await _userManager.ConfirmEmailAsync(user, code);
        return result.Succeeded
            ? View("ConfirmEmail")
            : RedirectToAction(nameof(HomeController.Error), "Home");
    }

    [HttpGet]
    [AllowAnonymous]
    public IActionResult ForgotPassword()
    {
        return View(new ForgotPasswordViewModel());
    }

    [HttpPost]
    [AllowAnonymous]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ForgotPassword(ForgotPasswordViewModel model, CancellationToken ct)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var user = await _userManager.FindByEmailAsync(model.Email);
        if (user is null || !await _userManager.IsEmailConfirmedAsync(user))
        {
            return RedirectToAction(nameof(ForgotPasswordConfirmation));
        }

        var code = await _userManager.GeneratePasswordResetTokenAsync(user);
        var callbackUrl = Url.ResetPasswordCallbackLink(user.Id, code, Request.Scheme);
        var encodedLink = HtmlEncoder.Default.Encode(callbackUrl);

        await _emailSender.SendEmailAsync(
            model.Email,
            "Reset Password",
            $"Please reset your password by clicking here: <a href='{encodedLink}'>Reset Password</a>",
            ct);

        return RedirectToAction(nameof(ForgotPasswordConfirmation));
    }

    [HttpGet]
    [AllowAnonymous]
    public IActionResult ForgotPasswordConfirmation()
    {
        return View();
    }

    [HttpGet]
    [AllowAnonymous]
    public IActionResult ResetPassword(string? code = null)
    {
        if (string.IsNullOrWhiteSpace(code))
        {
            return BadRequest("A code must be supplied for password reset.");
        }

        return View(new ResetPasswordViewModel { Code = code });
    }

    [HttpPost]
    [AllowAnonymous]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ResetPassword(ResetPasswordViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        if (string.IsNullOrWhiteSpace(model.Code))
        {
            ModelState.AddModelError(string.Empty, "A valid reset code is required.");
            return View(model);
        }

        var user = await _userManager.FindByEmailAsync(model.Email);
        if (user is null)
        {
            return RedirectToAction(nameof(ResetPasswordConfirmation));
        }

        var result = await _userManager.ResetPasswordAsync(user, model.Code, model.Password);
        if (result.Succeeded)
        {
            return RedirectToAction(nameof(ResetPasswordConfirmation));
        }

        AddIdentityErrors(result);
        return View(model);
    }

    [HttpGet]
    [AllowAnonymous]
    public IActionResult ResetPasswordConfirmation()
    {
        return View();
    }

    [HttpGet]
    [AllowAnonymous]
    public IActionResult AccessDenied()
    {
        return View();
    }

    private void AddIdentityErrors(IdentityResult result)
    {
        foreach (var error in result.Errors)
        {
            ModelState.AddModelError(string.Empty, error.Description);
        }
    }

    private IActionResult RedirectToLocal(string? returnUrl)
    {
        if (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl))
        {
            return Redirect(returnUrl);
        }

        return RedirectToAction(nameof(HomeController.Index), "Home");
    }

    private static string DeriveUserNameFromEmail(string email)
    {
        if (string.IsNullOrWhiteSpace(email))
        {
            return string.Empty;
        }

        var atIndex = email.IndexOf('@', StringComparison.Ordinal);
        var localPart = atIndex > 0 ? email[..atIndex] : email;

        var sanitized = new StringBuilder(localPart.Length);
        foreach (var ch in localPart)
        {
            if (char.IsLetterOrDigit(ch) || ch is '_' or '.' or '-')
            {
                sanitized.Append(ch);
            }
        }

        return sanitized.ToString();
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "User {UserName} logged in.")]
    private static partial void LogUserLoggedIn(ILogger logger, string userName);

    [LoggerMessage(Level = LogLevel.Warning, Message = "User account {UserIdentifier} locked out.")]
    private static partial void LogUserLockedOut(ILogger logger, string userIdentifier);

    [LoggerMessage(Level = LogLevel.Information, Message = "User {UserId} logged in with 2FA.")]
    private static partial void LogUserLoggedInWith2fa(ILogger logger, string userId);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Invalid authenticator code entered for user {UserId}.")]
    private static partial void LogInvalidAuthenticatorCode(ILogger logger, string userId);

    [LoggerMessage(Level = LogLevel.Information, Message = "User {UserId} logged in with a recovery code.")]
    private static partial void LogUserLoggedInWithRecoveryCode(ILogger logger, string userId);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Invalid recovery code entered for user {UserId}.")]
    private static partial void LogInvalidRecoveryCode(ILogger logger, string userId);

    [LoggerMessage(Level = LogLevel.Information, Message = "User {UserId} registered with password.")]
    private static partial void LogUserRegistered(ILogger logger, string userId);

    [LoggerMessage(Level = LogLevel.Information, Message = "User logged out.")]
    private static partial void LogUserLoggedOut(ILogger logger);

    [LoggerMessage(Level = LogLevel.Information, Message = "User logged in with {Provider} provider.")]
    private static partial void LogUserLoggedInExternal(ILogger logger, string provider);

    [LoggerMessage(Level = LogLevel.Information, Message = "User created an account using {Provider} provider.")]
    private static partial void LogUserCreatedExternal(ILogger logger, string provider);
}
