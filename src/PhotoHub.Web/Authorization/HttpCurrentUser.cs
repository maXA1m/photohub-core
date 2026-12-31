using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using PhotoHub.Application.Common.Interfaces;
using PhotoHub.Infrastructure.Identity;

namespace PhotoHub.Web.Authorization;

public sealed class HttpCurrentUser : ICurrentUser
{
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly IApplicationDbContext _db;

    private string? _cachedIdentityUserId;
    private int? _cachedDomainUserId;
    private bool _domainUserIdResolved;

    public HttpCurrentUser(IHttpContextAccessor httpContextAccessor, IApplicationDbContext db)
    {
        _httpContextAccessor = httpContextAccessor;
        _db = db;
    }

    public bool IsAuthenticated =>
        _httpContextAccessor.HttpContext?.User?.Identity?.IsAuthenticated ?? false;

    public string? IdentityUserId =>
        _httpContextAccessor.HttpContext?.User?.FindFirstValue(ClaimTypes.NameIdentifier);

    public string? UserName =>
        _httpContextAccessor.HttpContext?.User?.Identity?.Name;

    public bool IsAdmin =>
        _httpContextAccessor.HttpContext?.User?.IsInRole(IdentityRoles.Admin) ?? false;

    public async Task<int?> GetDomainUserIdAsync(CancellationToken ct = default)
    {
        var identityUserId = IdentityUserId;
        if (string.IsNullOrWhiteSpace(identityUserId))
        {
            return null;
        }

        if (_domainUserIdResolved && string.Equals(_cachedIdentityUserId, identityUserId, StringComparison.Ordinal))
        {
            return _cachedDomainUserId;
        }

        _cachedIdentityUserId = identityUserId;
        _cachedDomainUserId = await _db.AppUsers
            .AsNoTracking()
            .Where(u => u.IdentityUserId == identityUserId)
            .Select(u => (int?)u.Id)
            .FirstOrDefaultAsync(ct);
        _domainUserIdResolved = true;

        return _cachedDomainUserId;
    }
}
