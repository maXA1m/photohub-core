using PhotoHub.Application.Common.Models;

namespace PhotoHub.Application.Common.Interfaces;

public interface IIdentityService
{
    Task<Result<string>> CreateUserAsync(
        string userName,
        string email,
        string? password,
        CancellationToken ct = default);

    Task<Result> AddExternalLoginAsync(
        string identityUserId,
        string loginProvider,
        string providerKey,
        string? providerDisplayName,
        CancellationToken ct = default);

    Task DeleteUserAsync(string identityUserId, CancellationToken ct = default);
}
