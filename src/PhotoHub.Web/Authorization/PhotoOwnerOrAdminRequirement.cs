using Microsoft.AspNetCore.Authorization;

namespace PhotoHub.Web.Authorization;

public sealed class PhotoOwnerOrAdminRequirement : IAuthorizationRequirement;
