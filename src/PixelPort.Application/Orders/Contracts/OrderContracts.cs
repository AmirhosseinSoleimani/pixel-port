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
    decimal TotalPrice);

public sealed record OrderDto(
    Guid Id,
    string OrderNumber,
    OrderStatus Status,
    decimal TotalAmount,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    IReadOnlyList<OrderLineDto> Items);
