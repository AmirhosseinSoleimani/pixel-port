using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PixelPort.Domain.Users;

namespace PixelPort.Infrastructure.Persistence.Configurations.Users;

public sealed class OtpSessionConfiguration : IEntityTypeConfiguration<OtpSession>
{
    public void Configure(EntityTypeBuilder<OtpSession> builder)
    {
        builder.ToTable("OtpSessions", table =>
            table.HasCheckConstraint("CK_OtpSessions_FailedAttempts", "\"FailedAttempts\" >= 0"));

        builder.HasKey(x => x.Id);
        builder.Property(x => x.PhoneNumber).HasMaxLength(20).IsRequired();
        builder.Property(x => x.CodeHash).HasMaxLength(128).IsRequired();

        builder.HasIndex(x => new { x.PhoneNumber, x.CreatedAt });
        builder.HasIndex(x => x.ExpiresAt);
    }
}