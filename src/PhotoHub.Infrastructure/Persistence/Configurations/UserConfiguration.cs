using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PhotoHub.Domain.Users;
using PhotoHub.Infrastructure.Identity;

namespace PhotoHub.Infrastructure.Persistence.Configurations;

internal sealed class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.ToTable("Users");

        builder.HasKey(u => u.Id);

        builder.Property(u => u.IdentityUserId)
            .IsRequired()
            .HasMaxLength(450);

        builder.HasIndex(u => u.IdentityUserId)
            .IsUnique();

        builder.HasOne<ApplicationUser>()
            .WithOne()
            .HasForeignKey<User>(u => u.IdentityUserId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Property(u => u.UserName)
            .IsRequired()
            .HasMaxLength(User.MaxUserNameLength);

        builder.HasIndex(u => u.UserName)
            .IsUnique();

        builder.Property(u => u.IsPrivate)
            .IsRequired();

        builder.Property(u => u.CreatedAtUtc)
            .IsRequired();

        builder.ComplexProperty(u => u.Profile, profile =>
        {
            profile.Property(p => p.RealName)
                .HasColumnName("RealName")
                .HasMaxLength(UserProfile.MaxRealNameLength);

            profile.Property(p => p.About)
                .HasColumnName("About")
                .HasMaxLength(UserProfile.MaxAboutLength);

            profile.Property(p => p.Website)
                .HasColumnName("Website")
                .HasMaxLength(UserProfile.MaxWebsiteLength);

            profile.Property(p => p.Gender)
                .HasColumnName("Gender")
                .HasConversion<string>()
                .HasMaxLength(20)
                .IsRequired();

            profile.Property(p => p.AvatarFileName)
                .HasColumnName("AvatarFileName")
                .HasMaxLength(UserProfile.MaxAvatarFileNameLength);
        });

        builder.ComplexProperty(u => u.Theme, theme =>
        {
            theme.Property(t => t.Mode)
                .HasColumnName("ThemeMode")
                .HasConversion<string>()
                .HasMaxLength(16)
                .IsRequired();

            theme.Property(t => t.Accent)
                .HasColumnName("ThemeAccent")
                .HasConversion<string>()
                .HasMaxLength(16)
                .IsRequired();
        });

        builder.Navigation(u => u.Followings).UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.Navigation(u => u.Followers).UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.Navigation(u => u.BlockedUsers).UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.Navigation(u => u.BlockedByUsers).UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.Navigation(u => u.Bookmarks).UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.Navigation(u => u.Photos).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
