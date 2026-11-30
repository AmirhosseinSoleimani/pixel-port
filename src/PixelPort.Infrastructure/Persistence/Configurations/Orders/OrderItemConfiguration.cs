using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PixelPort.Domain.Orders;

namespace PixelPort.Infrastructure.Persistence.Configurations.Orders;

public sealed class OrderItemConfiguration : IEntityTypeConfiguration<OrderItem>
{
    public void Configure(EntityTypeBuilder<OrderItem> builder)
    {
        builder.ToTable("OrderItems", table =>
        {
            table.HasCheckConstraint("CK_OrderItems_Quantity", "\"Quantity\" > 0");
            table.HasCheckConstraint("CK_OrderItems_BasePrice", "\"UnitBasePrice\" >= 0");
            table.HasCheckConstraint("CK_OrderItems_Discount", "\"UnitDiscountAmount\" >= 0 AND \"UnitDiscountAmount\" <= \"UnitBasePrice\"");
            table.HasCheckConstraint("CK_OrderItems_Platform", "\"Platform\" IN (1, 2)");
            table.HasCheckConstraint("CK_OrderItems_Capacity", "\"CapacityType\" IN (1, 2, 3)");
        });

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Platform).HasConversion<int>();
        builder.Property(x => x.CapacityType).HasConversion<int>();
        builder.Property(x => x.UnitBasePrice).HasPrecision(18, 2);
        builder.Property(x => x.UnitDiscountAmount).HasPrecision(18, 2);
        builder.Ignore(x => x.UnitPrice);
        builder.Ignore(x => x.TotalPrice);

        builder.HasOne(x => x.ProductVariant)
            .WithMany()
            .HasForeignKey(x => x.ProductVariantId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => x.OrderId);
        builder.HasIndex(x => x.ProductVariantId);
    }
}