using PixelPort.Domain.Enums;
using PixelPort.Domain.Products;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace PixelPort.Domain;

public sealed class ProductImage
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ProductId { get; set; }
    public Product Product { get; set; } = null!;
    public required string Url { get; set; }
    public ProductImageType Type { get; set; }
    public int SortOrder { get; set; }
}
