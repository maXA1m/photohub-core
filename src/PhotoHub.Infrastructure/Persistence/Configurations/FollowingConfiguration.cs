using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PhotoHub.Domain.Users;

namespace PhotoHub.Infrastructure.Persistence.Configurations;

internal sealed class FollowingConfiguration : IEntityTypeConfiguration<Following>
{
    public void Configure(EntityTypeBuilder<Following> builder)
    {
        builder.ToTable(
            "Followings",
            table => table.HasCheckConstraint("CK_Followings_NoSelfFollow", "FollowerId <> FollowedUserId"));

        builder.HasKey(f => new { f.FollowerId, f.FollowedUserId });

        builder.Property(f => f.CreatedAtUtc)
            .IsRequired();

        builder.HasOne(f => f.Follower)
            .WithMany(u => u.Followings)
            .HasForeignKey(f => f.FollowerId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(f => f.FollowedUser)
            .WithMany(u => u.Followers)
            .HasForeignKey(f => f.FollowedUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
