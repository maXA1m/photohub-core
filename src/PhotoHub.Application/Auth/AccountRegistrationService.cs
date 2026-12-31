using Microsoft.EntityFrameworkCore;
using PhotoHub.Application.Common.Interfaces;
using PhotoHub.Application.Common.Models;
using PhotoHub.Domain.Common;
using PhotoHub.Domain.Users;

namespace PhotoHub.Application.Auth;

public sealed class AccountRegistrationService : IAccountRegistrationService
{
    private readonly IIdentityService _identityService;
    private readonly IApplicationDbContext _db;
    private readonly TimeProvider _timeProvider;

    public AccountRegistrationService(
        IIdentityService identityService,
        IApplicationDbContext db,
        TimeProvider timeProvider)
    {
        _identityService = identityService;
        _db = db;
        _timeProvider = timeProvider;
    }

    public async Task<Result<string>> RegisterWithPasswordAsync(
        string userName,
        string email,
        string password,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(password))
        {
            return Result<string>.Failure(
                Error.Validation("auth.empty_password", "Password is required."));
        }

        return await RegisterCoreAsync(
            userName,
            email,
            password,
            externalLogin: null,
            ct);
    }

    public async Task<Result<string>> RegisterExternalAsync(
        string userName,
        string email,
        string loginProvider,
        string providerKey,
        string? providerDisplayName,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(loginProvider) || string.IsNullOrWhiteSpace(providerKey))
        {
            return Result<string>.Failure(
                Error.Validation("auth.invalid_external_login", "External login provider and key are required."));
        }

        return await RegisterCoreAsync(
            userName,
            email,
            password: null,
            new ExternalLoginInfo(loginProvider.Trim(), providerKey.Trim(), providerDisplayName?.Trim()),
            ct);
    }

    private async Task<Result<string>> RegisterCoreAsync(
        string userName,
        string email,
        string? password,
        ExternalLoginInfo? externalLogin,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(email))
        {
            return Result<string>.Failure(Error.Validation("auth.empty_email", "Email address is required."));
        }

        var now = _timeProvider.GetUtcNow();

        // Validate domain username invariants before touching the Identity store.
        string normalizedUserName;
        try
        {
            var probe = User.Create("validation-probe", userName, now);
            normalizedUserName = probe.UserName;
        }
        catch (DomainException ex)
        {
            return Result<string>.Failure(Error.Validation(ex.Code, ex.Message));
        }

        var normalizedLower = normalizedUserName.ToLowerInvariant();
#pragma warning disable CA1304, CA1311, CA1862 // EF Core translates parameterless ToLower() to SQL LOWER().
        var userNameTaken = await _db.AppUsers
            .AsNoTracking()
            .AnyAsync(u => u.UserName.ToLower() == normalizedLower, ct);
#pragma warning restore CA1304, CA1311, CA1862

        if (userNameTaken)
        {
            return Result<string>.Failure(
                Error.Conflict("user.username_taken", $"Username '{normalizedUserName}' is already taken."));
        }

        var identityResult = await _identityService.CreateUserAsync(
            normalizedUserName,
            email.Trim(),
            password,
            ct);

        if (identityResult.IsFailure)
        {
            return Result<string>.Failure(identityResult.Error!);
        }

        var identityUserId = identityResult.Value;

        try
        {
            if (externalLogin is not null)
            {
                var linkResult = await _identityService.AddExternalLoginAsync(
                    identityUserId,
                    externalLogin.LoginProvider,
                    externalLogin.ProviderKey,
                    externalLogin.ProviderDisplayName,
                    ct);

                if (linkResult.IsFailure)
                {
                    await TryDeleteIdentityUserAsync(identityUserId);
                    return Result<string>.Failure(linkResult.Error!);
                }
            }

            var domainUser = User.Create(identityUserId, normalizedUserName, now);
            _db.AppUsers.Add(domainUser);
            await _db.SaveChangesAsync(ct);

            return Result<string>.Success(identityUserId);
        }
        catch (DomainException ex)
        {
            await TryDeleteIdentityUserAsync(identityUserId);
            return Result<string>.Failure(Error.Validation(ex.Code, ex.Message));
        }
        catch
        {
            await TryDeleteIdentityUserAsync(identityUserId);
            throw;
        }
    }

    private async Task TryDeleteIdentityUserAsync(string identityUserId)
    {
        try
        {
            await _identityService.DeleteUserAsync(identityUserId, CancellationToken.None);
        }
        catch
        {
            // Best-effort rollback of Identity user if domain persistence failed.
        }
    }

    private sealed record ExternalLoginInfo(
        string LoginProvider,
        string ProviderKey,
        string? ProviderDisplayName);
}
