using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PhotoHub.Domain.Photos;

namespace PhotoHub.Infrastructure.Persistence.Configurations;

internal sealed class LikeConfiguration : IEntityTypeConfiguration<Like>
{
    public void Configure(EntityTypeBuilder<Like> builder)
    {
        builder.ToTable("Likes");

        builder.HasKey(l => l.Id);

        builder.Property(l => l.CreatedAtUtc)
            .IsRequired();

        builder.HasIndex(l => new { l.PhotoId, l.UserId })
            .IsUnique();

        builder.HasOne(l => l.Photo)
            .WithMany(p => p.Likes)
            .HasForeignKey(l => l.PhotoId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(l => l.User)
            .WithMany()
            .HasForeignKey(l => l.UserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
