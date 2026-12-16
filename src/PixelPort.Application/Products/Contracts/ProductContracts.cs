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
    decimal DiscountPercent,
    decimal FinalPrice,
    int StockQuantity,
    bool IsActive)
{
    public decimal DiscountAmount => BasePrice - FinalPrice;
}

public sealed record ProductImageDto(Guid Id, string Url, ProductImageType Type, int SortOrder);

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
    decimal DiscountPercent,
    bool IsInStock,
    bool IsPublished,
    string? ShortDescription,
    decimal? AverageRating,
    int ReviewCount)
{
    public string Slug => Code;
    public decimal? StartingBasePrice => StartingPrice;
}

public sealed record ProductDetailDto(
    ProductCardDto Card,
    string ContentHtml,
    int ContentSchemaVersion,
    IReadOnlyList<string> GalleryImages,
    IReadOnlyList<ProductVariantDto> Offers,
    IReadOnlyList<CategoryDto> Categories,
    IReadOnlyList<TagDto> Tags);

public sealed record CategoryDto(Guid Id, string Name, string Code)
{
    public string Slug => Code;
}

public sealed record TagDto(Guid Id, string Title, string Code, bool IsHomeSection, int SortOrder);

public sealed record FilterOptionsDto(
    IReadOnlyList<CategoryDto> Categories,
    IReadOnlyList<Platform> Platforms,
    IReadOnlyList<CapacityType> Capacities,
    decimal? MinPrice,
    decimal? MaxPrice);

public sealed record HomeDto(
    IReadOnlyList<ProductCardDto> NewReleases,
    IReadOnlyList<ProductCardDto> RecentlyAdded,
    IReadOnlyList<ProductCardDto> DiscountedGames,
    IReadOnlyList<ProductCardDto> BiggestDiscounts,
    IReadOnlyList<ProductCardDto> Popular,
    IReadOnlyList<ProductCardDto> MostViewed,
    IReadOnlyList<ProductCardDto> FeaturedGames);

public sealed record ProductUpsertRequest(
    string Title,
    string Slug,
    string? ShortDescription,
    string? ContentHtml,
    DateOnly? ReleaseDate,
    bool IsPublished,
    bool IsFeatured,
    IReadOnlyCollection<Guid>? CategoryIds,
    IReadOnlyCollection<Guid>? TagIds,
    string? CoverImageUrl);

public sealed record ProductVariantUpsertRequest(
    Platform Platform,
    CapacityType Capacity,
    decimal BasePrice,
    decimal DiscountPercent,
    int StockQuantity,
    bool IsActive = true,
    string? DemoAccessInformation = null);
