namespace PhotoHub.Application.Common.Interfaces;

public interface ICurrentUser
{
    bool IsAuthenticated { get; }

    string? IdentityUserId { get; }

    string? UserName { get; }

    bool IsAdmin { get; }

    Task<int?> GetDomainUserIdAsync(CancellationToken ct = default);
}
