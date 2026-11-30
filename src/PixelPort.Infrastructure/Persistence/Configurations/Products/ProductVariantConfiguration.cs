using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PixelPort.Domain.Products;

namespace PixelPort.Infrastructure.Persistence.Configurations.Products;

public sealed class ProductVariantConfiguration : IEntityTypeConfiguration<ProductVariant>
{
    public void Configure(EntityTypeBuilder<ProductVariant> builder)
    {
        builder.ToTable("ProductVariants", table =>
        {
            table.HasCheckConstraint("CK_ProductVariants_BasePrice", "\"BasePrice\" >= 0");
            table.HasCheckConstraint("CK_ProductVariants_Discount", "\"DiscountAmount\" >= 0 AND \"DiscountAmount\" <= \"BasePrice\"");
            table.HasCheckConstraint("CK_ProductVariants_Stock", "\"StockQuantity\" >= 0");
            table.HasCheckConstraint("CK_ProductVariants_Platform", "\"Platform\" IN (1, 2)");
            table.HasCheckConstraint("CK_ProductVariants_Capacity", "\"Capacity\" IN (1, 2, 3)");
        });

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Platform).HasConversion<int>();
        builder.Property(x => x.Capacity).HasConversion<int>();
        builder.Property(x => x.BasePrice).HasPrecision(18, 2);
        builder.Property(x => x.DiscountAmount).HasPrecision(18, 2);
        builder.Ignore(x => x.Price);

        builder.HasOne(x => x.Product)
            .WithMany(x => x.ProductVariants)
            .HasForeignKey(x => x.ProductId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => new { x.ProductId, x.Platform, x.Capacity }).IsUnique();
    }
}