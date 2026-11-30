using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace PixelPort.Domain.Products;

public sealed class ProductContent
{
    public Guid ProductId { get; set; }
    public string ContentJson { get; set; } = string.Empty;
    public int SchemaVersion { get; set; } = 1;
    public DateTimeOffset UpdatedAt { get; set; }
    public Product product { get; set; } = null;

}
