using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using PhotoHub.Application.Common.Interfaces;
using PhotoHub.Domain.Moderation;
using PhotoHub.Domain.Photos;
using PhotoHub.Domain.Users;
using PhotoHub.Infrastructure.Identity;

namespace PhotoHub.Infrastructure.Persistence;

public sealed class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
    : IdentityDbContext<ApplicationUser>(options), IApplicationDbContext
{
    public DbSet<User> AppUsers => Set<User>();

    public DbSet<Photo> Photos => Set<Photo>();

    public DbSet<Comment> Comments => Set<Comment>();

    public DbSet<Like> Likes => Set<Like>();

    public DbSet<Bookmark> Bookmarks => Set<Bookmark>();

    public DbSet<Filter> Filters => Set<Filter>();

    public DbSet<Tag> Tags => Set<Tag>();

    public DbSet<PhotoTag> PhotoTags => Set<PhotoTag>();

    public DbSet<Following> Followings => Set<Following>();

    public DbSet<UserBlock> UserBlocks => Set<UserBlock>();

    public DbSet<UserVerification> UserVerifications => Set<UserVerification>();

    public DbSet<PhotoReport> PhotoReports => Set<PhotoReport>();

    public DbSet<UserReport> UserReports => Set<UserReport>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        base.OnModelCreating(builder);
        builder.ApplyConfigurationsFromAssembly(typeof(ApplicationDbContext).Assembly);

        if (Database.IsSqlite())
        {
            ApplySqliteDateTimeOffsetConverters(builder);
        }
    }

    private static void ApplySqliteDateTimeOffsetConverters(ModelBuilder builder)
    {
        var converter = new DateTimeOffsetToBinaryConverter();

        foreach (var entityType in builder.Model.GetEntityTypes())
        {
            ApplyConverterRecursively(entityType, converter);
        }
    }

    private static void ApplyConverterRecursively(IMutableTypeBase typeBase, ValueConverter converter)
    {
        foreach (var property in typeBase.GetProperties())
        {
            if (property.ClrType == typeof(DateTimeOffset) || property.ClrType == typeof(DateTimeOffset?))
            {
                property.SetValueConverter(converter);
            }
        }

        foreach (var complexProperty in typeBase.GetComplexProperties())
        {
            ApplyConverterRecursively(complexProperty.ComplexType, converter);
        }
    }
}
