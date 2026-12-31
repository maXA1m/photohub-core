using Microsoft.AspNetCore.Authorization;
using PhotoHub.Application.Common.Interfaces;
using PhotoHub.Infrastructure.Identity;

namespace PhotoHub.Web.Authorization;

public sealed class PhotoOwnerOrAdminHandler : AuthorizationHandler<PhotoOwnerOrAdminRequirement, int>
{
    private readonly ICurrentUser _currentUser;

    public PhotoOwnerOrAdminHandler(ICurrentUser currentUser)
    {
        _currentUser = currentUser;
    }

    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        PhotoOwnerOrAdminRequirement requirement,
        int resource)
    {
        if (!_currentUser.IsAuthenticated)
        {
            return;
        }

        if (_currentUser.IsAdmin || context.User.IsInRole(IdentityRoles.Admin))
        {
            context.Succeed(requirement);
            return;
        }

        var domainUserId = await _currentUser.GetDomainUserIdAsync();
        if (domainUserId.HasValue && domainUserId.Value == resource)
        {
            context.Succeed(requirement);
        }
    }
}
