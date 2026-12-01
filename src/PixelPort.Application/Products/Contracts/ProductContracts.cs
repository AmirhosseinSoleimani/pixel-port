using PixelPort.Domain.Enums;

namespace PixelPort.Application.Products.Contracts;

public sealed class ProductQuery
{
    public string? Search { get; set; }
    public Guid? CategoryId { get; set; }
    public Platform? Platform { get; set; }
    public CapacityType? Capacity { get; set; }
    public decimal? MinPrice { get; set; }
    public decimal? MaxPrice { get; set; }
    public bool DiscountedOnly { get; set; }
    public bool InStockOnly { get; set; }
    public bool IncludeUnpublished { get; set; }
    public string? Sort { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 12;
}

public sealed record ProductVariantDto(
    Guid Id,
    Platform Platform,
    CapacityType Capacity,
    decimal BasePrice,
    decimal DiscountAmount,
    decimal Price,
    int StockQuantity);

public sealed record ProductImageDto(
    Guid Id,
    string Url,
    ProductImageType Type,
    int SortOrder);

public sealed record ProductCardDto(
    Guid Id,
    string Title,
    string Code,
    string? CoverImageUrl,
    DateOnly? ReleaseDate,
    IReadOnlyList<Platform> AvailablePlatforms,
    decimal? StartingPrice,
    decimal? StartingFinalPrice,
    decimal? StartingDiscountAmount,
    bool IsInStock,
    bool IsPublished);

public sealed record ProductDetailDto(
    ProductCardDto Product,
    string ContentJson,
    int ContentSchemaVersion,
    IReadOnlyList<ProductImageDto> Images,
    IReadOnlyList<ProductVariantDto> Variants,
    IReadOnlyList<CategoryDto> Categories,
    IReadOnlyList<TagDto> Tags);

public sealed record CategoryDto(Guid Id, string Name, string Code);

public sealed record TagDto(Guid Id, string Title, string Code);

public sealed record FilterOptionsDto(
    IReadOnlyList<CategoryDto> Categories,
    IReadOnlyList<Platform> Platforms,
    IReadOnlyList<CapacityType> Capacities,
    decimal? MinPrice,
    decimal? MaxPrice);

public sealed record HomeDto(
    IReadOnlyList<ProductCardDto> NewReleases,
    IReadOnlyList<ProductCardDto> RecentlyAdded,
    IReadOnlyList<ProductCardDto> Discounted,
    IReadOnlyList<ProductCardDto> BiggestDiscounts,
    IReadOnlyList<ProductCardDto> BestSellers);

public sealed record ProductUpsertRequest(
    string Title,
    string Code,
    string? ContentJson,
    int ContentSchemaVersion,
    DateOnly? ReleaseDate,
    bool IsPublished,
    IReadOnlyCollection<Guid>? CategoryIds,
    IReadOnlyCollection<Guid>? TagIds);

public sealed record ProductVariantUpsertRequest(
    Platform Platform,
    CapacityType Capacity,
    decimal BasePrice,
    decimal DiscountAmount,
    int StockQuantity);
