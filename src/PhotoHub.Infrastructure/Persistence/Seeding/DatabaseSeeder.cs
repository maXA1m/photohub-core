using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using PhotoHub.Domain.Photos;
using PhotoHub.Domain.Users;
using PhotoHub.Infrastructure.Identity;

namespace PhotoHub.Infrastructure.Persistence.Seeding;

public sealed partial class DatabaseSeeder
{
    private const string DefaultDevAdminPassword = "DemoAdmin1!";
    private const string DefaultDevDemoUserPassword = "DemoUser1!";

    private readonly ApplicationDbContext _dbContext;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly RoleManager<IdentityRole> _roleManager;
    private readonly SeedOptions _options;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<DatabaseSeeder> _logger;

    public DatabaseSeeder(
        ApplicationDbContext dbContext,
        UserManager<ApplicationUser> userManager,
        RoleManager<IdentityRole> roleManager,
        IOptions<SeedOptions> options,
        TimeProvider timeProvider,
        ILogger<DatabaseSeeder> logger)
    {
        ArgumentNullException.ThrowIfNull(options);

        _dbContext = dbContext;
        _userManager = userManager;
        _roleManager = roleManager;
        _options = options.Value;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    public async Task SeedAsync(CancellationToken ct = default)
    {
        await EnsureDatabaseSchemaAsync(ct);
        await EnsureRolesAsync(ct);
        await EnsureFiltersAsync(ct);
        await EnsureTagsAsync(ct);

        if (!_options.Enabled)
        {
            return;
        }

        await EnsureAdminAccountAsync(ct);
        await EnsureDemoAccountsAsync(ct);
        await EnsureDemoPhotosAsync(ct);
    }

    private async Task EnsureDatabaseSchemaAsync(CancellationToken ct)
    {
        if (_dbContext.Database.IsRelational() && _dbContext.Database.GetMigrations().Any())
        {
            await _dbContext.Database.MigrateAsync(ct);
        }
        else
        {
            await _dbContext.Database.EnsureCreatedAsync(ct);
        }
    }

    private async Task EnsureRolesAsync(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();

        if (!await _roleManager.RoleExistsAsync(IdentityRoles.Admin))
        {
            var result = await _roleManager.CreateAsync(new IdentityRole(IdentityRoles.Admin));
            if (!result.Succeeded)
            {
                var errors = string.Join(" ", result.Errors.Select(e => e.Description));
                throw new InvalidOperationException($"Failed to create role '{IdentityRoles.Admin}': {errors}");
            }
        }
    }

    private async Task EnsureFiltersAsync(CancellationToken ct)
    {
        var existingNames = await _dbContext.Filters
            .AsNoTracking()
            .Select(f => f.Name)
            .ToHashSetAsync(StringComparer.OrdinalIgnoreCase, ct);

        var added = false;
        foreach (var filterName in DefaultSeedData.FilterNames)
        {
            if (!existingNames.Contains(filterName))
            {
                _dbContext.Filters.Add(Filter.Create(filterName));
                existingNames.Add(filterName);
                added = true;
            }
        }

        if (added)
        {
            await _dbContext.SaveChangesAsync(ct);
        }
    }

    private async Task EnsureTagsAsync(CancellationToken ct)
    {
        var existingNames = await _dbContext.Tags
            .AsNoTracking()
            .Select(t => t.Name)
            .ToHashSetAsync(StringComparer.OrdinalIgnoreCase, ct);

        var added = false;
        foreach (var tagName in DefaultSeedData.TagNames)
        {
            if (!existingNames.Contains(tagName))
            {
                _dbContext.Tags.Add(Tag.Create(tagName));
                existingNames.Add(tagName);
                added = true;
            }
        }

        if (added)
        {
            await _dbContext.SaveChangesAsync(ct);
        }
    }

    private async Task EnsureAdminAccountAsync(CancellationToken ct)
    {
        var adminUserName = string.IsNullOrWhiteSpace(_options.AdminUserName)
            ? "photohub_admin"
            : _options.AdminUserName.Trim();

        var adminEmail = string.IsNullOrWhiteSpace(_options.AdminEmail)
            ? "admin@photohub.example"
            : _options.AdminEmail.Trim();

        var adminPassword = string.IsNullOrWhiteSpace(_options.AdminPassword)
            ? DefaultDevAdminPassword
            : _options.AdminPassword;

        var identityUser = await EnsureIdentityUserAsync(adminUserName, adminEmail, adminPassword, ct);
        if (!await _userManager.IsInRoleAsync(identityUser, IdentityRoles.Admin))
        {
            var roleResult = await _userManager.AddToRoleAsync(identityUser, IdentityRoles.Admin);
            if (!roleResult.Succeeded)
            {
                var errors = string.Join(" ", roleResult.Errors.Select(e => e.Description));
                throw new InvalidOperationException($"Failed to assign Admin role to '{adminUserName}': {errors}");
            }
        }

        await EnsureDomainUserAsync(
            identityUser.Id,
            adminUserName,
            UserProfile.Create("PhotoHub Admin", "Official platform administrator.", null, Gender.Unspecified),
            ct);
    }

    private async Task EnsureDemoAccountsAsync(CancellationToken ct)
    {
        var demoPassword = string.IsNullOrWhiteSpace(_options.DemoUserPassword)
            ? DefaultDevDemoUserPassword
            : _options.DemoUserPassword;

        foreach (var demoUser in DefaultSeedData.DemoUsers)
        {
            var identityUser = await EnsureIdentityUserAsync(demoUser.UserName, demoUser.Email, demoPassword, ct);
            var profile = UserProfile.Create(demoUser.RealName, demoUser.About, null, demoUser.Gender);
            await EnsureDomainUserAsync(identityUser.Id, demoUser.UserName, profile, ct);
        }
    }

    private async Task EnsureDemoPhotosAsync(CancellationToken ct)
    {
        if (await _dbContext.Photos.AsNoTracking().AnyAsync(ct))
        {
            return;
        }

        var usersByName = await _dbContext.AppUsers
            .AsNoTracking()
            .ToDictionaryAsync(u => u.UserName, u => u.Id, StringComparer.OrdinalIgnoreCase, ct);

        var filtersByName = await _dbContext.Filters
            .AsNoTracking()
            .ToDictionaryAsync(f => f.Name, f => f.Id, StringComparer.OrdinalIgnoreCase, ct);

        var tagsByName = await _dbContext.Tags
            .AsNoTracking()
            .ToDictionaryAsync(t => t.Name, t => t.Id, StringComparer.OrdinalIgnoreCase, ct);

        var now = _timeProvider.GetUtcNow();
        var createdPhotos = new List<(Photo Photo, IReadOnlyList<string> Tags)>();

        for (var i = 0; i < DefaultSeedData.DemoPhotos.Count; i++)
        {
            var definition = DefaultSeedData.DemoPhotos[i];
            if (!usersByName.TryGetValue(definition.OwnerUserName, out var ownerId) ||
                !filtersByName.TryGetValue(definition.FilterName, out var filterId))
            {
                continue;
            }

            var camera = CameraMetadata.Create(
                definition.Manufacturer,
                definition.Model,
                definition.Iso,
                definition.Exposure,
                definition.Aperture,
                definition.FocalLength);

            var createdAt = now.AddHours(-(DefaultSeedData.DemoPhotos.Count - i));
            var photo = Photo.Create(
                ownerId,
                filterId,
                definition.FileName,
                definition.Description,
                camera,
                createdAt);

            _dbContext.Photos.Add(photo);
            createdPhotos.Add((photo, definition.Tags));
        }

        if (createdPhotos.Count == 0)
        {
            return;
        }

        await _dbContext.SaveChangesAsync(ct);

        foreach (var (photo, tagNames) in createdPhotos)
        {
            var tagIds = tagNames
                .Where(tagsByName.ContainsKey)
                .Select(name => tagsByName[name])
                .ToList();

            if (tagIds.Count > 0)
            {
                photo.ReplaceTags(tagIds);
            }
        }

        await _dbContext.SaveChangesAsync(ct);
        LogDemoPhotosSeeded(_logger, createdPhotos.Count);
    }

    private async Task<ApplicationUser> EnsureIdentityUserAsync(
        string userName,
        string email,
        string password,
        CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();

        var existing = await _userManager.FindByNameAsync(userName);
        if (existing is not null)
        {
            return existing;
        }

        var user = new ApplicationUser
        {
            UserName = userName,
            Email = email,
            EmailConfirmed = true,
        };

        var result = await _userManager.CreateAsync(user, password);
        if (!result.Succeeded)
        {
            var errors = string.Join(" ", result.Errors.Select(e => e.Description));
            throw new InvalidOperationException($"Failed to seed identity user '{userName}': {errors}");
        }

        return user;
    }

    private async Task EnsureDomainUserAsync(
        string identityUserId,
        string userName,
        UserProfile profile,
        CancellationToken ct)
    {
        var exists = await _dbContext.AppUsers
            .AsNoTracking()
            .AnyAsync(u => u.IdentityUserId == identityUserId, ct);

        if (exists)
        {
            return;
        }

        var domainUser = User.Create(identityUserId, userName, _timeProvider.GetUtcNow(), profile);
        _dbContext.AppUsers.Add(domainUser);
        await _dbContext.SaveChangesAsync(ct);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Seeded {PhotoCount} demo photos.")]
    private static partial void LogDemoPhotosSeeded(ILogger logger, int photoCount);
}
