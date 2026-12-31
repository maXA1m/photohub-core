using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using PhotoHub.Application.Admin;
using PhotoHub.Application.Auth;
using PhotoHub.Application.Comments;
using PhotoHub.Application.Likes;
using PhotoHub.Application.Photos;
using PhotoHub.Application.Tags;
using PhotoHub.Application.Users;

namespace PhotoHub.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.TryAddSingleton(TimeProvider.System);

        services.AddScoped<IPhotoService, PhotoService>();
        services.AddScoped<ICommentService, CommentService>();
        services.AddScoped<ILikeService, LikeService>();
        services.AddScoped<IUserService, UserService>();
        services.AddScoped<ITagService, TagService>();
        services.AddScoped<IAccountRegistrationService, AccountRegistrationService>();
        services.AddScoped<IAdminService, AdminService>();

        return services;
    }
}
