using PixelPort.Domain.Enums;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace PixelPort.Domain.Products;

public sealed class ProductVariant
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ProductId { get; set; }
    public Product Product { get; set; } = null!;
    public Platform Platform { get; set; }
    public CapacityType Capacity {  get; set; }
    public decimal BasePrice { get; set; }
    public decimal Price => BasePrice - DiscountAmount;
    public decimal DiscountAmount { get; set; }
    public int StockQuantity { get; set; }
}
