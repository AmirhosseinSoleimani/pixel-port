using PixelPort.Domain.Enums;
using PixelPort.Domain.Library;
using PixelPort.Domain.Products;

namespace PixelPort.Domain.Orders;

public sealed class OrderItem
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid OrderId { get; set; }
    public Order Order { get; set; } = null!;
    public Guid ProductVariantId { get; set; }
    public ProductVariant ProductVariant { get; set; } = null!;
    public Platform Platform { get; set; }
    public CapacityType CapacityType { get; set; }
    public int Quantity { get; set; } = 1;
    public decimal UnitBasePrice { get; set; }
    public decimal UnitDiscountAmount { get; set; }
    public decimal UnitPrice => UnitBasePrice - UnitDiscountAmount;
    public decimal TotalPrice => Quantity * UnitPrice;
    public List<DigitalLicense> DigitalLicenses { get; set; } = [];
}
