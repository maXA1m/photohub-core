using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PhotoHub.Domain.Photos;

namespace PhotoHub.Infrastructure.Persistence.Configurations;

internal sealed class PhotoConfiguration : IEntityTypeConfiguration<Photo>
{
    public void Configure(EntityTypeBuilder<Photo> builder)
    {
        builder.ToTable("Photos");

        builder.HasKey(p => p.Id);

        builder.Property(p => p.FileName)
            .IsRequired()
            .HasMaxLength(Photo.MaxFileNameLength);

        builder.Property(p => p.Description)
            .HasMaxLength(Photo.MaxDescriptionLength);

        builder.Property(p => p.ViewsCount)
            .IsRequired();

        builder.Property(p => p.CreatedAtUtc)
            .IsRequired();

        builder.HasOne(p => p.Owner)
            .WithMany(u => u.Photos)
            .HasForeignKey(p => p.OwnerId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(p => p.Filter)
            .WithMany()
            .HasForeignKey(p => p.FilterId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.ComplexProperty(p => p.Camera, camera =>
        {
            camera.Property(c => c.Manufacturer)
                .HasColumnName("CameraManufacturer")
                .HasMaxLength(CameraMetadata.MaxManufacturerLength);

            camera.Property(c => c.Model)
                .HasColumnName("CameraModel")
                .HasMaxLength(CameraMetadata.MaxModelLength);

            camera.Property(c => c.Iso)
                .HasColumnName("CameraIso");

            camera.Property(c => c.Exposure)
                .HasColumnName("CameraExposure");

            camera.Property(c => c.Aperture)
                .HasColumnName("CameraAperture");

            camera.Property(c => c.FocalLength)
                .HasColumnName("CameraFocalLength");
        });

        builder.Navigation(p => p.Likes).UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.Navigation(p => p.Comments).UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.Navigation(p => p.PhotoTags).UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.Navigation(p => p.Bookmarks).UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasIndex(p => new { p.OwnerId, p.CreatedAtUtc });
        builder.HasIndex(p => p.CreatedAtUtc);
    }
}
