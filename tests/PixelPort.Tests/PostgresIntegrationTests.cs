using Microsoft.EntityFrameworkCore;
using PixelPort.Application;
using PixelPort.Domain;
using PixelPort.Domain.Products;
using PixelPort.Infrastructure.Persistence;
using Xunit;

namespace PixelPort.Tests;

// Run deliberately with: dotnet test --filter Category=Integration
// Use a DEDICATED disposable test database; do not point this at your normal development DB.
[CollectionDefinition("Postgres tests", DisableParallelization = true)]
public sealed class PostgresCollectionDefinition { }

[Collection("Postgres tests")]
public sealed class PostgresIntegrationTests
{
    private static readonly CancellationToken Ct = CancellationToken.None;

    private static async Task<StoreDb> DbAsync()
    {
        var connection = Environment.GetEnvironmentVariable("PIXELPORT_TEST_DATABASE");
        Assert.False(string.IsNullOrWhiteSpace(connection),
            "Set PIXELPORT_TEST_DATABASE to a disposable PostgreSQL test database before running integration tests.");
        var options = new DbContextOptionsBuilder<StoreDb>().UseNpgsql(connection).Options;
        var db = new StoreDb(options);
        await db.Database.MigrateAsync();
        return db;
    }

    private static string Phone() => "+989" + Random.Shared.NextInt64(100_000_000L, 999_999_999L);
    private static async Task<User> CreateUserAsync(StoreDb db, UserRole role = UserRole.Customer)
    {
        var user = new User { PhoneNumber = Phone(), FirstName = "Test", LastName = "Player", Email = "player@example.test", Role = role };
        db.Users.Add(user);
        await db.SaveChangesAsync();
        return user;
    }

    private static async Task<(Product Product, ProductOffer Offer)> CreateGameAsync(StoreDb db, int stock = 3)
    {
        var id = Guid.NewGuid();
        var product = new Product
        {
            Id = id, Title = "Integration Game", Slug = "integration-" + id.ToString("N"),
            ShortDescription = "Test game", ReleaseDate = new DateOnly(2024, 1, 1), IsPublished = true,
            PublishedAt = DateTimeOffset.UtcNow
        };
        var offer = new ProductOffer { ProductId = id, Platform = GamePlatform.PS5, Capacity = 2,
            BasePrice = 1000, DiscountPercent = 25, StockQuantity = stock, IsActive = true };
        product.Offers.Add(offer);
        db.Products.Add(product);
        await db.SaveChangesAsync();
        return (product, offer);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task Otp_Is_Single_Use_Session_Rotates_And_Admin_Is_Restricted()
    {
        await using var db = await DbAsync();
        var auth = new AuthService(db);
        var number = Phone();
        var otp = await auth.StartAsync(new(number), Ct);
        await Assert.ThrowsAsync<AppException>(() => auth.VerifyAsync(new(otp.OtpSessionId, "12345"), Ct));
        var first = await auth.VerifyAsync(new(otp.OtpSessionId, "00000"), Ct);
        Assert.Equal(UserRole.Customer, first.User.Role);
        Assert.Equal(401, (await Assert.ThrowsAsync<AppException>(() => auth.RequireAsync(null, false, Ct))).StatusCode);
        Assert.Equal(403, (await Assert.ThrowsAsync<AppException>(() => auth.RequireAsync(first.SessionId, true, Ct))).StatusCode);
        Assert.Equal(400, (await Assert.ThrowsAsync<AppException>(() => auth.VerifyAsync(new(otp.OtpSessionId, "00000"), Ct))).StatusCode);
        var secondOtp = await auth.StartAsync(new(number), Ct);
        var second = await auth.VerifyAsync(new(secondOtp.OtpSessionId, "00000"), Ct);
        Assert.NotEqual(first.SessionId, second.SessionId);
        Assert.Equal(401, (await Assert.ThrowsAsync<AppException>(() => auth.RequireAsync(first.SessionId, false, Ct))).StatusCode);
        var user = await auth.RequireAsync(second.SessionId, false, Ct);
        await auth.LogoutAsync(user, Ct);
        Assert.Equal(401, (await Assert.ThrowsAsync<AppException>(() => auth.RequireAsync(second.SessionId, false, Ct))).StatusCode);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task Checkout_Requires_Profile_And_Payment_Is_Idempotent()
    {
        await using var db = await DbAsync();
        var (_, offer) = await CreateGameAsync(db, 2);
        var user = await CreateUserAsync(db);
        var commerce = new CommerceService(db);
        await commerce.AddCartAsync(user, new(offer.Id, 1), Ct);
        user.FirstName = null;
        await db.SaveChangesAsync();
        Assert.Equal(409, (await Assert.ThrowsAsync<AppException>(() => commerce.CheckoutAsync(user, Ct))).StatusCode);
        user.FirstName = "Test";await db.SaveChangesAsync();
        var order = await commerce.CheckoutAsync(user, Ct);
        Assert.Equal(750, order.TotalAmount);
        var first = await commerce.SimulateAsync(user, order.Id, Ct);
        var second = await commerce.SimulateAsync(user, order.Id, Ct);
        Assert.Equal(first.Payment.Id, second.Payment.Id);
        Assert.Equal(OrderStatus.Paid, second.Order.Status);
        Assert.Equal(1, await db.ProductOffers.AsNoTracking().Where(x => x.Id == offer.Id).Select(x => x.StockQuantity).SingleAsync());
        var library = await commerce.LibraryAsync(user, 1, 10, Ct);
        Assert.Single(library.Items);
        var history = await commerce.PaymentsAsync(user.Id, 1, 10, Ct);
        Assert.Single(history.Items);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task Concurrent_Payments_Cannot_Oversell_One_Item()
    {
        Guid offerId, userId1, userId2, orderId1, orderId2;
        await using (var setup = await DbAsync())
        {
            var (_, offer) = await CreateGameAsync(setup, 1);
            var one = await CreateUserAsync(setup);
            var two = await CreateUserAsync(setup);
            var c = new CommerceService(setup);
            await c.AddCartAsync(one, new(offer.Id, 1), Ct);
            await c.AddCartAsync(two, new(offer.Id, 1), Ct);
            var order1 = await c.CheckoutAsync(one, Ct);
            var order2 = await c.CheckoutAsync(two, Ct);
            offerId = offer.Id;userId1 = one.Id;userId2 = two.Id;orderId1 = order1.Id;orderId2 = order2.Id;
        }
        await using var db1 = await DbAsync();
        await using var db2 = await DbAsync();
        var user1 = await db1.Users.SingleAsync(x => x.Id == userId1);
        var user2 = await db2.Users.SingleAsync(x => x.Id == userId2);
        var c1 = new CommerceService(db1);
        var c2 = new CommerceService(db2);
        var outcomes = await Task.WhenAll(
            Attempt(() => c1.SimulateAsync(user1, orderId1, Ct)),
            Attempt(() => c2.SimulateAsync(user2, orderId2, Ct)));
        Assert.Equal(1, outcomes.Count(x => x));
        Assert.Equal(0, await db1.ProductOffers.AsNoTracking().Where(x => x.Id == offerId)
            .Select(x => x.StockQuantity).SingleAsync());
    }

    private static async Task<bool> Attempt(Func<Task<PaymentResultDto>> payment)
    {
        try {await payment();return true;}
        catch (AppException e) when (e.StatusCode == 409) {return false;}
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task Search_Homepage_Reviews_And_Discount_Ranking_Use_Persisted_Data()
    {
        await using var db = await DbAsync();
        var (game, _) = await CreateGameAsync(db);
        var user = await CreateUserAsync(db);
        var catalog = new CatalogService(db);
        var search = await catalog.SearchAsync(new ProductQuery { Q = "Integration Game", Platform = GamePlatform.PS5,
            Capacity = 2, DiscountedOnly = true, MinPrice = 700, MaxPrice = 900 }, Ct);
        Assert.Contains(search.Items, x => x.Id == game.Id);
        await catalog.SubmitReviewAsync(user, game.Id, new(5, "Superb"), false, Ct);
        await Assert.ThrowsAsync<AppException>(() => catalog.SubmitReviewAsync(user, game.Id, new(4, "Duplicate"), false, Ct));
        var detail = await catalog.DetailAsync(game.Id, false, Ct);
        Assert.Equal(5, detail.Card.AverageRating);
        Assert.Equal(1, detail.Card.ReviewCount);
        Assert.Contains(await catalog.TopRatedAsync(50, Ct), x => x.Id == game.Id);
        Assert.Contains(await catalog.BiggestDiscountsAsync(50, Ct), x => x.Id == game.Id);
    }
}
