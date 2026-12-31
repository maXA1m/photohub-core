using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using PhotoHub.Application.Common.Interfaces;
using PhotoHub.Domain.Photos;
using PhotoHub.Domain.Users;
using PhotoHub.Infrastructure.Identity;
using PhotoHub.Infrastructure.Persistence;

namespace PhotoHub.Application.Tests;

internal static class TestDbContextFactory
{
    public static async Task<TestDbScope> CreateAsync(CancellationToken ct = default)
    {
        var connection = new SqliteConnection("DataSource=:memory:");
        await connection.OpenAsync(ct);

        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlite(connection)
            .Options;

        var dbContext = new ApplicationDbContext(options);
        await dbContext.Database.EnsureCreatedAsync(ct);

        return new TestDbScope(connection, dbContext);
    }
}

internal sealed class TestDbScope(SqliteConnection connection, ApplicationDbContext dbContext) : IAsyncDisposable
{
    private readonly SqliteConnection _connection = connection;

    public ApplicationDbContext DbContext { get; } = dbContext;

    public async Task<User> SeedUserAsync(
        string userName,
        string? realName = null,
        DateTimeOffset? createdAtUtc = null,
        CancellationToken ct = default)
    {
        var identityUser = new ApplicationUser
        {
            Id = Guid.NewGuid().ToString("N"),
            UserName = userName,
            NormalizedUserName = userName.ToUpperInvariant(),
            Email = $"{userName}@example.test",
            NormalizedEmail = $"{userName}@example.test".ToUpperInvariant(),
            EmailConfirmed = true,
            SecurityStamp = Guid.NewGuid().ToString("N"),
        };

        DbContext.Users.Add(identityUser);

        var profile = UserProfile.Create(realName, null, null, Gender.Unspecified);
        var user = User.Create(
            identityUser.Id,
            userName,
            createdAtUtc ?? new DateTimeOffset(2026, 6, 15, 12, 0, 0, TimeSpan.Zero),
            profile);

        DbContext.AppUsers.Add(user);
        await DbContext.SaveChangesAsync(ct);
        return user;
    }

    public async Task<Filter> SeedFilterAsync(string name = "pure", CancellationToken ct = default)
    {
        var normalized = name.Trim().ToLowerInvariant();
        var existing = await DbContext.Filters.FirstOrDefaultAsync(f => f.Name == normalized, ct);
        if (existing is not null)
        {
            return existing;
        }

        var filter = Filter.Create(normalized);
        DbContext.Filters.Add(filter);
        await DbContext.SaveChangesAsync(ct);
        return filter;
    }

    public async Task<Photo> SeedPhotoAsync(
        int ownerId,
        int filterId,
        string fileName,
        string? description = null,
        CameraMetadata? camera = null,
        DateTimeOffset? createdAtUtc = null,
        CancellationToken ct = default)
    {
        var photo = Photo.Create(
            ownerId,
            filterId,
            fileName,
            description,
            camera,
            createdAtUtc ?? new DateTimeOffset(2026, 6, 15, 12, 0, 0, TimeSpan.Zero));

        DbContext.Photos.Add(photo);
        await DbContext.SaveChangesAsync(ct);
        return photo;
    }

    public async ValueTask DisposeAsync()
    {
        await DbContext.DisposeAsync();
        await _connection.DisposeAsync();
    }
}

internal sealed class FakeCurrentUser : ICurrentUser
{
    private int? _domainUserId;

    public bool IsAuthenticated => _domainUserId.HasValue;

    public string? IdentityUserId { get; private set; }

    public string? UserName { get; private set; }

    public bool IsAdmin { get; private set; }

    public void SetUser(User user, bool isAdmin = false)
    {
        _domainUserId = user.Id;
        IdentityUserId = user.IdentityUserId;
        UserName = user.UserName;
        IsAdmin = isAdmin;
    }

    public void SetAnonymous()
    {
        _domainUserId = null;
        IdentityUserId = null;
        UserName = null;
        IsAdmin = false;
    }

    public Task<int?> GetDomainUserIdAsync(CancellationToken ct = default)
    {
        return Task.FromResult(_domainUserId);
    }
}

internal sealed class FixedTimeProvider(DateTimeOffset initialUtcNow) : TimeProvider
{
    private DateTimeOffset _utcNow = initialUtcNow;

    public void Advance(TimeSpan delta)
    {
        _utcNow = _utcNow.Add(delta);
    }

    public override DateTimeOffset GetUtcNow() => _utcNow;
}
