using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PixelPort.Domain.Products;

namespace PixelPort.Infrastructure.Persistence.Configurations.Products;

public sealed class ProductContentConfiguration : IEntityTypeConfiguration<ProductContent>
{
    public void Configure(EntityTypeBuilder<ProductContent> builder)
    {
        builder.ToTable("ProductContents", table =>
            table.HasCheckConstraint("CK_ProductContents_SchemaVersion", "\"SchemaVersion\" > 0"));

        builder.HasKey(x => x.ProductId);
        builder.Property(x => x.ContentJson).HasColumnType("text").IsRequired();

        builder.HasOne(x => x.product)
            .WithOne(x => x.Content)
            .HasForeignKey<ProductContent>(x => x.ProductId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}