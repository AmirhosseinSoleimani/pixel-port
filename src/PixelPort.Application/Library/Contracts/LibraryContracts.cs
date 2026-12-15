using PixelPort.Domain.Enums;

namespace PixelPort.Application.Library.Contracts;

public sealed record AddDigitalLicenseRequest(
    string Username,
    string Password,
    string? BackupCode);

public sealed record LicenseInventorySummaryDto(
    Guid ProductVariantId,
    int Available,
    int Assigned);

public sealed record LibraryItemSummaryDto(
    Guid Id,
    Guid OrderItemId,
    string OrderNumber,
    string Title,
    string? CoverImageUrl,
    Platform Platform,
    CapacityType Capacity,
    DateTimeOffset PurchasedAt);

public sealed record LibraryItemDetailDto(
    Guid Id,
    Guid OrderItemId,
    string OrderNumber,
    string Title,
    string? CoverImageUrl,
    Platform Platform,
    CapacityType Capacity,
    DateTimeOffset PurchasedAt,
    string Username,
    string Password,
    string? BackupCode,
    string InstructionsJson);
