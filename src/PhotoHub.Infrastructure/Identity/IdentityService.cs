using Microsoft.AspNetCore.Identity;
using PhotoHub.Application.Common.Interfaces;
using PhotoHub.Application.Common.Models;

namespace PhotoHub.Infrastructure.Identity;

public sealed class IdentityService : IIdentityService
{
    private readonly UserManager<ApplicationUser> _userManager;

    public IdentityService(UserManager<ApplicationUser> userManager)
    {
        _userManager = userManager;
    }

    public async Task<Result<string>> CreateUserAsync(
        string userName,
        string email,
        string? password,
        CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();

        var appUser = new ApplicationUser
        {
            UserName = userName,
            Email = email,
        };

        var result = password is null
            ? await _userManager.CreateAsync(appUser)
            : await _userManager.CreateAsync(appUser, password);

        if (!result.Succeeded)
        {
            return Result<string>.Failure(
                Error.Validation("identity.create_failed", FormatErrors(result)));
        }

        return Result<string>.Success(appUser.Id);
    }

    public async Task<Result> AddExternalLoginAsync(
        string identityUserId,
        string loginProvider,
        string providerKey,
        string? providerDisplayName,
        CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();

        var user = await _userManager.FindByIdAsync(identityUserId);
        if (user is null)
        {
            return Result.Failure(
                Error.NotFound("identity.user_not_found", "Identity user was not found."));
        }

        var loginInfo = new UserLoginInfo(
            loginProvider,
            providerKey,
            string.IsNullOrWhiteSpace(providerDisplayName) ? loginProvider : providerDisplayName);

        var result = await _userManager.AddLoginAsync(user, loginInfo);
        if (!result.Succeeded)
        {
            return Result.Failure(
                Error.Validation("identity.external_login_failed", FormatErrors(result)));
        }

        return Result.Success();
    }

    public async Task DeleteUserAsync(string identityUserId, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();

        var user = await _userManager.FindByIdAsync(identityUserId);
        if (user is not null)
        {
            await _userManager.DeleteAsync(user);
        }
    }

    private static string FormatErrors(IdentityResult result)
    {
        var messages = result.Errors
            .Select(e => e.Description)
            .Where(d => !string.IsNullOrWhiteSpace(d))
            .ToArray();

        return messages.Length > 0
            ? string.Join(" ", messages)
            : "Identity operation failed.";
    }
}
