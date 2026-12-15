using PixelPort.Domain.Enums;
using PixelPort.Domain.Library;

namespace PixelPort.Domain.Products;

public sealed class ProductVariant
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ProductId { get; set; }
    public Product Product { get; set; } = null!;
    public Platform Platform { get; set; }
    public CapacityType Capacity { get; set; }
    public decimal BasePrice { get; set; }
    public decimal Price => BasePrice - DiscountAmount;
    public decimal DiscountAmount { get; set; }
    public int StockQuantity { get; set; }
    public List<DigitalLicense> DigitalLicenses { get; set; } = [];
}
