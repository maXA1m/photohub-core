using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PhotoHub.Domain.Photos;

namespace PhotoHub.Infrastructure.Persistence.Configurations;

internal sealed class FilterConfiguration : IEntityTypeConfiguration<Filter>
{
    public void Configure(EntityTypeBuilder<Filter> builder)
    {
        builder.ToTable("Filters");

        builder.HasKey(f => f.Id);

        builder.Property(f => f.Name)
            .IsRequired()
            .HasMaxLength(Filter.MaxNameLength);

        builder.HasIndex(f => f.Name)
            .IsUnique();
    }
}
