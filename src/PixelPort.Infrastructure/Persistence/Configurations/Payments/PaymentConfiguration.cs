using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PixelPort.Domain.Payments;

namespace PixelPort.Infrastructure.Persistence.Configurations.Payments;

public sealed class PaymentConfiguration : IEntityTypeConfiguration<Payment>
{
    public void Configure(EntityTypeBuilder<Payment> builder)
    {
        builder.ToTable("Payments", table =>
        {
            table.HasCheckConstraint("CK_Payments_Amount", "\"Amount\" >= 0");
            table.HasCheckConstraint("CK_Payments_Status", "\"Status\" IN (1, 2, 3, 4)");
        });

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Amount).HasPrecision(18, 2);
        builder.Property(x => x.Status).HasConversion<int>();
        builder.Property(x => x.Gateway).HasMaxLength(50);
        builder.Property(x => x.GatewayRequestId).HasMaxLength(100);
        builder.Property(x => x.GatewayReferenceId).HasMaxLength(100);
        builder.Property(x => x.PaitAt).HasColumnName("PaidAt");

        builder.HasOne(x => x.Order)
            .WithMany(x => x.Payments)
            .HasForeignKey(x => x.OrderId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => x.OrderId);
        builder.HasIndex(x => new { x.Status, x.CreatedAt });
    }
}