using PixelPort.Domain.Orders;
using PixelPort.Domain.Products;

namespace PixelPort.Domain.Library;

public sealed class DigitalLicense
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ProductVariantId { get; set; }
    public ProductVariant ProductVariant { get; set; } = null!;
    public Guid? OrderItemId { get; set; }
    public OrderItem? OrderItem { get; set; }
    public required string EncryptedUsername { get; set; }
    public required string EncryptedPassword { get; set; }
    public string? EncryptedBackupCode { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? AssignedAt { get; set; }
}
