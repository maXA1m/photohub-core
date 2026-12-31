using Microsoft.EntityFrameworkCore;
using PhotoHub.Domain.Moderation;
using PhotoHub.Domain.Photos;
using PhotoHub.Domain.Users;

namespace PhotoHub.Application.Common.Interfaces;

public interface IApplicationDbContext
{
    DbSet<User> AppUsers { get; }

    DbSet<Photo> Photos { get; }

    DbSet<Comment> Comments { get; }

    DbSet<Like> Likes { get; }

    DbSet<Bookmark> Bookmarks { get; }

    DbSet<Filter> Filters { get; }

    DbSet<Tag> Tags { get; }

    DbSet<PhotoTag> PhotoTags { get; }

    DbSet<Following> Followings { get; }

    DbSet<UserBlock> UserBlocks { get; }

    DbSet<UserVerification> UserVerifications { get; }

    DbSet<PhotoReport> PhotoReports { get; }

    DbSet<UserReport> UserReports { get; }

    Task<int> SaveChangesAsync(CancellationToken ct = default);
}
