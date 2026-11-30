using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PixelPort.Domain.Carts;
using PixelPort.Domain.Enums;
using PixelPort.Domain.Orders;
using PixelPort.Domain.Payments;
using PixelPort.Domain.Products;
using PixelPort.Domain.Users;
using CartItemEntity = PixelPort.Domain.User.CartItem;
using UserEntity = PixelPort.Domain.Users.User;

namespace PixelPort.Infrastructure.Persistence.Configurations;

public sealed class CartConfiguration : IEntityTypeConfiguration<Cart>
{
    public void Configure(EntityTypeBuilder<Cart> builder)
    {
        builder.ToTable("Carts");
        builder.HasKey(x => x.Id);

        builder.HasOne(x => x.User)
            .WithOne(x => x.Cart)
            .HasForeignKey<Cart>(x => x.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(x => x.UserId).IsUnique();
    }
}

public sealed class CartItemConfiguration : IEntityTypeConfiguration<CartItemEntity>
{
    public void Configure(EntityTypeBuilder<CartItemEntity> builder)
    {
        builder.ToTable("CartItems", table =>
            table.HasCheckConstraint("CK_CartItems_Quantity", "\"Quantity\" > 0"));

        builder.HasKey(x => x.Id);

        builder.HasOne(x => x.Cart)
            .WithMany(x => x.Items)
            .HasForeignKey(x => x.CartId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(x => x.ProductVariant)
            .WithMany()
            .HasForeignKey(x => x.ProductVariantId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => new { x.CartId, x.ProductVariantId }).IsUnique();
    }
}

public sealed class OrderConfiguration : IEntityTypeConfiguration<Order>
{
    public void Configure(EntityTypeBuilder<Order> builder)
    {
        builder.ToTable("Orders", table =>
            table.HasCheckConstraint("CK_Orders_Status", "\"Status\" IN (1, 2, 3, 4)"));

        builder.HasKey(x => x.Id);
        builder.Property(x => x.OrderNumber).HasMaxLength(50).IsRequired();
        builder.Property(x => x.Status).HasConversion<int>();
        builder.Ignore(x => x.TotlaAmount);

        builder.HasOne(x => x.User)
            .WithMany(x => x.Orders)
            .HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(x => x.Items)
            .WithOne(x => x.Order)
            .HasForeignKey(x => x.OrderId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasMany(x => x.Payments)
            .WithOne(x => x.Order)
            .HasForeignKey(x => x.OrderId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Navigation(x => x.User).UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.Navigation(x => x.Items).UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasIndex(x => x.OrderNumber).IsUnique();
        builder.HasIndex(x => new { x.UserId, x.Status, x.CreatedAt });
    }
}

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