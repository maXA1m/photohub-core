using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PhotoHub.Domain.Photos;

namespace PhotoHub.Infrastructure.Persistence.Configurations;

internal sealed class TagConfiguration : IEntityTypeConfiguration<Tag>
{
    public void Configure(EntityTypeBuilder<Tag> builder)
    {
        builder.ToTable("Tags");

        builder.HasKey(t => t.Id);

        builder.Property(t => t.Name)
            .IsRequired()
            .HasMaxLength(Tag.MaxNameLength);

        builder.HasIndex(t => t.Name)
            .IsUnique();

        builder.Navigation(t => t.PhotoTags).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
