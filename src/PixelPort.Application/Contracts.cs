using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using PixelPort.Domain;
using PixelPort.Domain.Products;

namespace PixelPort.Application;

public interface IStoreDb
{
    DbSet<User> Users { get; }
    DbSet<OtpSession> OtpSessions { get; }
    DbSet<Product> Products { get; }
    DbSet<ProductImage> ProductImages { get; }
    DbSet<ProductOffer> ProductOffers { get; }
    DbSet<Category> Categories { get; }
    DbSet<ProductCategory> ProductCategories { get; }
    DbSet<CartItem> CartItems { get; }
    DbSet<Order> Orders { get; }
    DbSet<OrderItem> OrderItems { get; }
    DbSet<PaymentTransaction> PaymentTransactions { get; }
    DbSet<ProductReview> ProductReviews { get; }
    DatabaseFacade Database { get; }
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}

public sealed class AppException(int statusCode, string message) : Exception(message)
{
    public int StatusCode { get; } = statusCode;
}

public sealed record OtpStartRequest(string PhoneNumber);
public sealed record OtpVerifyRequest(Guid OtpSessionId, string Code);
public sealed record OtpStartResponse(Guid OtpSessionId, DateTimeOffset ExpiresAt);
public sealed record LoginResponse(Guid SessionId, UserDto User);
public sealed record UserDto(Guid Id, string PhoneNumber, string? FirstName, string? LastName, string? Email,
    DateOnly? BirthDate, string? Gender, UserRole Role, bool IsProfileComplete);
public sealed record UpdateProfileRequest(string? FirstName, string? LastName, string? Email, DateOnly? BirthDate, string? Gender);
public sealed record PageResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount);

public sealed class ProductQuery
{
    public string? Q { get; set; }
    public Guid? CategoryId { get; set; }
    public GamePlatform? Platform { get; set; }
    public int? Capacity { get; set; }
    public decimal? MinPrice { get; set; }
    public decimal? MaxPrice { get; set; }
    public bool DiscountedOnly { get; set; }
    public bool InStockOnly { get; set; }
    public decimal? MinRating { get; set; }
    public string? Sort { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 12;
}

public sealed record OfferDto(Guid Id, GamePlatform Platform, int Capacity, decimal BasePrice,
    decimal DiscountPercent, decimal FinalPrice, int StockQuantity, bool IsActive,
    string? DemoAccessInformation);
public sealed record ProductCardDto(Guid Id, string Title, string Slug, string CoverImageUrl, string ShortDescription,
    DateOnly ReleaseDate, IReadOnlyList<GamePlatform> AvailablePlatforms, decimal? StartingBasePrice,
    decimal? StartingFinalPrice, decimal? DiscountPercent, decimal AverageRating, int ReviewCount, bool IsInStock,
    bool IsFeatured, bool IsPublished);
public sealed record CategoryDto(Guid Id, string Name, string Slug);
public sealed record ProductDetailDto(ProductCardDto Card, string ContentHtml, IReadOnlyList<string> GalleryImages,
    IReadOnlyList<OfferDto> Offers, IReadOnlyList<CategoryDto> Categories);
public sealed record ReviewDto(Guid Id, Guid UserId, string UserName, int Rating, string Comment, DateTimeOffset CreatedAt);
public sealed record ReviewInput(int Rating, string? Comment);
public sealed record FilterOptionsDto(IReadOnlyList<CategoryDto> Categories, IReadOnlyList<GamePlatform> Platforms,
    IReadOnlyList<int> Capacities, decimal? MinPrice, decimal? MaxPrice);
public sealed record HomeDto(IReadOnlyList<ProductCardDto> NewReleases, IReadOnlyList<ProductCardDto> RecentlyAdded,
    IReadOnlyList<ProductCardDto> DiscountedGames, IReadOnlyList<ProductCardDto> BiggestDiscounts,
    IReadOnlyList<ProductCardDto> TopRated, IReadOnlyList<ProductCardDto> BestSellers,
    IReadOnlyList<ProductCardDto> FeaturedGames);

public sealed record AddCartItemRequest(Guid ProductOfferId, int Quantity);
public sealed record UpdateCartItemRequest(int Quantity);
public sealed record CartLineDto(Guid Id, Guid ProductOfferId, Guid ProductId, string Title, string CoverImageUrl,
    GamePlatform Platform, int Capacity, int Quantity, decimal BasePrice, decimal DiscountPercent,
    decimal UnitFinalPrice, decimal LineTotal, int AvailableStock);
public sealed record CartDto(IReadOnlyList<CartLineDto> Items, decimal TotalAmount, string Currency);
public sealed record OrderLineDto(Guid Id, Guid ProductId, string ProductTitle, string CoverImageUrl, GamePlatform Platform,
    int Capacity, int Quantity, decimal UnitBasePrice, decimal DiscountPercent, decimal UnitFinalPrice, decimal LineTotal);
public sealed record OrderDto(Guid Id, string OrderNumber, OrderStatus Status, decimal TotalAmount, string Currency,
    DateTimeOffset CreatedAt, DateTimeOffset? PaidAt, IReadOnlyList<OrderLineDto> Items);
public sealed record SimulatePaymentRequest(Guid OrderId);
public sealed record PaymentDto(Guid Id, Guid OrderId, decimal Amount, string Currency, PaymentStatus Status,
    string Provider, DateTimeOffset CompletedAt);
public sealed record PaymentResultDto(OrderDto Order, PaymentDto Payment);
public sealed record LibraryItemDto(Guid OrderItemId, Guid ProductId, string Title, string CoverImageUrl,
    GamePlatform Platform, int Capacity, int Quantity, DateTimeOffset PurchasedAt, string OrderNumber, OrderStatus PaymentStatus,
    string AccessInformation);

public sealed record ProductUpsertRequest(string Title, string Slug, string? ShortDescription, string? ContentHtml,
    string? CoverImageUrl, DateOnly ReleaseDate, bool IsPublished, bool IsFeatured, List<Guid>? CategoryIds);
public sealed record OfferUpsertRequest(GamePlatform Platform, int Capacity, decimal BasePrice, decimal DiscountPercent,
    int StockQuantity, bool IsActive, string? DemoAccessInformation = null);
public sealed record CategoryUpsertRequest(string Name, string Slug);
public sealed record AdminUserDto(Guid Id, string PhoneNumber, string? FirstName, string? LastName,
    string? Email, UserRole Role, DateTimeOffset CreatedAt);
public sealed record AdminDashboardDto(int TotalUsers, int TotalProducts, int TotalPaidOrders, decimal TotalRevenue,
    int TotalSuccessfulPayments, int TotalSoldItems, int LowStockOffers, IReadOnlyList<ProductCardDto> BestSellingProducts,
    IReadOnlyList<OrderDto> RecentOrders);

public static class AppValidation
{
    public static void Must(bool condition, string message, int status = 400)
    {
        if (!condition) throw new AppException(status, message);
    }
    public static int Limit(int value) => Math.Clamp(value, 1, 50);
    public static int Page(int value) => Math.Max(1, value);
    public static bool ProfileComplete(User user) => !string.IsNullOrWhiteSpace(user.FirstName)
        && !string.IsNullOrWhiteSpace(user.LastName) && !string.IsNullOrWhiteSpace(user.Email);
    public static UserDto ToDto(User user) => new(user.Id, user.PhoneNumber, user.FirstName, user.LastName,
        user.Email, user.BirthDate, user.Gender, user.Role, ProfileComplete(user));
    public static void CheckOffer(OfferUpsertRequest input)
    {
        Must(Enum.IsDefined(input.Platform), "Platform must be PS4 or PS5.");
        Must(input.Capacity is >= 1 and <= 10, "Capacity must be between 1 and 10.");
        Must(input.BasePrice >= 0, "BasePrice must not be negative.");
        Must(input.DiscountPercent is >= 0 and <= 100, "DiscountPercent must be between 0 and 100.");
        Must(input.StockQuantity >= 0, "StockQuantity must not be negative.");
        Must((input.DemoAccessInformation?.Length ?? 0) <= 500, "Demo access note cannot exceed 500 characters.");
    }
    public static void CheckReview(ReviewInput input)
    {
        Must(input.Rating is >= 1 and <= 5, "Rating must be between 1 and 5.");
        Must((input.Comment?.Length ?? 0) <= 1500, "Review comment is too long.");
    }
}
