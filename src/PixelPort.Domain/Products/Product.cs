using PixelPort.Domain.Enums;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace PixelPort.Domain.Products;

public sealed class Product
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public required string Title { get; set; }
    public required string Code { get; set; }
    public ProductContent? Content { get; set; }
    public bool IsPublished { get; set; }
    public DateTimeOffset? PublishedAt { get; set; }
    public DateOnly? ReleaseDate { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
    public List<ProductImage> Images { get; set; } = [];
    public List<ProductCategory> ProductCategories { get; set; } = [];
    public List<ProductTag> ProductTags { get; set; } = [];
    public List<ProductVariant> ProductVariants { get; set; } = [];
}
