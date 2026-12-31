using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PhotoHub.Domain.Users;

namespace PhotoHub.Infrastructure.Persistence.Configurations;

internal sealed class UserVerificationConfiguration : IEntityTypeConfiguration<UserVerification>
{
    public void Configure(EntityTypeBuilder<UserVerification> builder)
    {
        builder.ToTable("UserVerifications");

        builder.HasKey(v => v.UserId);

        builder.Property(v => v.VerifiedAtUtc)
            .IsRequired();

        builder.HasOne(v => v.User)
            .WithOne(u => u.Verification)
            .HasForeignKey<UserVerification>(v => v.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(v => v.VerifiedByAdmin)
            .WithMany()
            .HasForeignKey(v => v.VerifiedByAdminId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
