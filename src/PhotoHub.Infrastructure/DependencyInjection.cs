using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using PhotoHub.Application.Common.Interfaces;
using PhotoHub.Infrastructure.Email;
using PhotoHub.Infrastructure.Identity;
using PhotoHub.Infrastructure.Imaging;
using PhotoHub.Infrastructure.Persistence;
using PhotoHub.Infrastructure.Persistence.Seeding;
using PhotoHub.Infrastructure.Storage;

namespace PhotoHub.Infrastructure;

public static class DependencyInjection
{
    private const string SqliteProviderName = "Sqlite";
    private const string SqlServerProviderName = "SqlServer";

    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration,
        string contentRootPath,
        string webRootPath)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.TryAddSingleton(TimeProvider.System);

        ConfigureOptions(services, configuration, contentRootPath, webRootPath);
        ConfigureDatabase(services, configuration, contentRootPath);
        ConfigureIdentity(services);

        services.AddScoped<IApplicationDbContext>(sp => sp.GetRequiredService<ApplicationDbContext>());
        services.AddScoped<IIdentityService, IdentityService>();
        services.AddSingleton<IFileStorage, LocalFileStorage>();
        services.AddSingleton<IImageInspector, MetadataExtractorImageInspector>();
        services.AddSingleton<IEmailSender, LoggingEmailSender>();
        services.AddScoped<DatabaseSeeder>();

        return services;
    }

    private static void ConfigureOptions(
        IServiceCollection services,
        IConfiguration configuration,
        string contentRootPath,
        string webRootPath)
    {
        services.Configure<StorageOptions>(options =>
        {
            configuration.GetSection(StorageOptions.SectionName).Bind(options);

            if (string.IsNullOrWhiteSpace(configuration[$"{StorageOptions.SectionName}:WebRootPath"]))
            {
                options.WebRootPath = !string.IsNullOrWhiteSpace(webRootPath)
                    ? webRootPath
                    : Path.Combine(contentRootPath, "wwwroot");
            }
        });

        services.Configure<ImageUploadOptions>(configuration.GetSection(ImageUploadOptions.SectionName));
        services.Configure<SeedOptions>(configuration.GetSection(SeedOptions.SectionName));
    }

    private static void ConfigureDatabase(
        IServiceCollection services,
        IConfiguration configuration,
        string contentRootPath)
    {
        var provider = configuration["Database:Provider"];
        if (string.IsNullOrWhiteSpace(provider))
        {
            provider = SqliteProviderName;
        }

        var migrationsAssembly = typeof(ApplicationDbContext).Assembly.FullName;

        if (string.Equals(provider, SqlServerProviderName, StringComparison.OrdinalIgnoreCase))
        {
            var connectionString = configuration.GetConnectionString("DefaultConnection");
            if (string.IsNullOrWhiteSpace(connectionString))
            {
                throw new InvalidOperationException(
                    "Connection string 'DefaultConnection' is required when Database:Provider is set to 'SqlServer'.");
            }

            services.AddDbContext<ApplicationDbContext>(options =>
                options.UseSqlServer(connectionString, sql => sql.MigrationsAssembly(migrationsAssembly)));
        }
        else if (string.Equals(provider, SqliteProviderName, StringComparison.OrdinalIgnoreCase))
        {
            var rawConnectionString = configuration.GetConnectionString("SqliteConnection")
                ?? configuration.GetConnectionString("DefaultConnection");

            var resolvedConnectionString = ResolveSqliteConnectionString(rawConnectionString, contentRootPath);

            services.AddDbContext<ApplicationDbContext>(options =>
                options.UseSqlite(resolvedConnectionString, sqlite => sqlite.MigrationsAssembly(migrationsAssembly)));
        }
        else
        {
            throw new InvalidOperationException(
                $"Unsupported database provider '{provider}'. Supported values are '{SqliteProviderName}' and '{SqlServerProviderName}'.");
        }
    }

    private static string ResolveSqliteConnectionString(string? connectionString, string contentRootPath)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            var defaultPath = Path.Combine(contentRootPath, "App_Data", "photohub.db");
            var defaultDir = Path.GetDirectoryName(defaultPath);
            if (!string.IsNullOrWhiteSpace(defaultDir))
            {
                Directory.CreateDirectory(defaultDir);
            }

            return new SqliteConnectionStringBuilder { DataSource = defaultPath }.ToString();
        }

        var builder = new SqliteConnectionStringBuilder(connectionString);
        if (!string.IsNullOrWhiteSpace(builder.DataSource) &&
            !string.Equals(builder.DataSource, ":memory:", StringComparison.OrdinalIgnoreCase) &&
            builder.Mode != SqliteOpenMode.Memory)
        {
            if (!Path.IsPathRooted(builder.DataSource) && !string.IsNullOrWhiteSpace(contentRootPath))
            {
                builder.DataSource = Path.Combine(contentRootPath, builder.DataSource);
            }

            var directory = Path.GetDirectoryName(builder.DataSource);
            if (!string.IsNullOrWhiteSpace(directory))
            {
                Directory.CreateDirectory(directory);
            }
        }

        return builder.ToString();
    }

    private static void ConfigureIdentity(IServiceCollection services)
    {
        services
            .AddIdentity<ApplicationUser, IdentityRole>(options =>
            {
                options.Password.RequiredLength = 8;
                options.Password.RequireDigit = true;
                options.Password.RequireUppercase = true;
                options.Password.RequireLowercase = true;
                options.Password.RequireNonAlphanumeric = false;

                options.User.RequireUniqueEmail = true;

                options.Lockout.AllowedForNewUsers = true;
                options.Lockout.MaxFailedAccessAttempts = 10;
                options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(30);
            })
            .AddEntityFrameworkStores<ApplicationDbContext>()
            .AddDefaultTokenProviders();
    }
}
