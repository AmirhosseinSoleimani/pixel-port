using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace PixelPort.Domain.Products;

public sealed class Tag
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public required string Title { get; set; }
    public required string Code { get; set; }
    public bool IsActive { get; set; } = true;
    public List<ProductTag> ProductTags { get; set; } = [];
}
