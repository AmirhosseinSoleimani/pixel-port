using PixelPort.Domain.Enums;

namespace PixelPort.Application.Orders.Contracts;

public sealed record OrderLineDto(
    Guid Id,
    Guid ProductVariantId,
    string ProductTitle,
    string? CoverImageUrl,
    Platform Platform,
    CapacityType Capacity,
    int Quantity,
    decimal UnitBasePrice,
    decimal UnitDiscountAmount,
    decimal UnitPrice,
    decimal TotalPrice)
{
    public decimal LineTotal => TotalPrice;
    public decimal DiscountPercent => UnitBasePrice == 0 ? 0 : decimal.Round(UnitDiscountAmount * 100m / UnitBasePrice, 2);
}

public sealed record OrderDto(
    Guid Id,
    string OrderNumber,
    OrderStatus Status,
    decimal TotalAmount,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    IReadOnlyList<OrderLineDto> Items,
    DateTimeOffset? PaidAt = null);
