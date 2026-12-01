using PixelPort.Domain.Enums;

namespace PixelPort.Application.Carts.Contracts;

public sealed record AddCartItemRequest(Guid ProductVariantId, int Quantity);

public sealed record UpdateCartItemRequest(int Quantity);

public sealed record CartLineDto(
    Guid Id,
    Guid ProductVariantId,
    Guid ProductId,
    string ProductTitle,
    string? CoverImageUrl,
    Platform Platform,
    CapacityType Capacity,
    int Quantity,
    decimal BasePrice,
    decimal DiscountAmount,
    decimal UnitPrice,
    decimal LineTotal,
    int AvailableStock);

public sealed record CartDto(
    IReadOnlyList<CartLineDto> Items,
    decimal TotalAmount);
