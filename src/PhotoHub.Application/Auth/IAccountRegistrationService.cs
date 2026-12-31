using PhotoHub.Application.Common.Models;

namespace PhotoHub.Application.Auth;

public interface IAccountRegistrationService
{
    Task<Result<string>> RegisterWithPasswordAsync(
        string userName,
        string email,
        string password,
        CancellationToken ct = default);

    Task<Result<string>> RegisterExternalAsync(
        string userName,
        string email,
        string loginProvider,
        string providerKey,
        string? providerDisplayName,
        CancellationToken ct = default);
}
