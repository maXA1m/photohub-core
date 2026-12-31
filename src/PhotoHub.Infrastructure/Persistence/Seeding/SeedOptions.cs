namespace PhotoHub.Infrastructure.Persistence.Seeding;

public sealed class SeedOptions
{
    public const string SectionName = "Seed";

    public bool Enabled { get; set; } = true;

    public string AdminUserName { get; set; } = "photohub_admin";

    public string AdminEmail { get; set; } = "admin@photohub.example";

    public string? AdminPassword { get; set; }

    public string? DemoUserPassword { get; set; }
}
