using Microsoft.EntityFrameworkCore;
using PixelPort.Domain;

namespace PixelPort.Application;

public sealed class CatalogService(IStoreDb db)
{
    private static IQueryable<Product> Public(IStoreDb data) => data.Products.AsNoTracking().Where(p => p.IsPublished);

    private static ProductCardDto Card(Product p)
    {
        var stock = p.Offers.Where(o => o.IsActive && o.StockQuantity > 0)
            .OrderBy(o => Pricing.Calculate(o.BasePrice, o.DiscountPercent)).FirstOrDefault();
        var count = p.Reviews.Count;
        return new ProductCardDto(p.Id, p.Title, p.Slug, p.CoverImageUrl, p.ShortDescription,
            p.ReleaseDate, p.Offers.Where(o => o.IsActive).Select(o => o.Platform).Distinct().Order().ToArray(),
            stock?.BasePrice, stock is null ? null : Pricing.Calculate(stock.BasePrice, stock.DiscountPercent),
            stock?.DiscountPercent, count == 0 ? 0 : Math.Round((decimal)p.Reviews.Average(r => r.Rating), 2),
            count, stock is not null, p.IsFeatured, p.IsPublished);
    }

    public static OfferDto Offer(ProductOffer o, bool includeDemoAccess = false) => new(o.Id, o.Platform, o.Capacity, o.BasePrice,
        o.DiscountPercent, Pricing.Calculate(o.BasePrice, o.DiscountPercent), o.StockQuantity, o.IsActive,
        includeDemoAccess ? o.DemoAccessInformation : null);

    private async Task<IReadOnlyList<ProductCardDto>> CardsAsync(IQueryable<Product> products, int limit, CancellationToken ct)
    {
        var ids = await products.Select(p => p.Id).Take(AppValidation.Limit(limit)).ToListAsync(ct);
        return await CardsByIdsAsync(ids, ct);
    }

    public async Task<IReadOnlyList<ProductCardDto>> CardsByIdsAsync(IReadOnlyList<Guid> ids, CancellationToken ct)
    {
        if (ids.Count == 0) return [];
        var rows = await db.Products.AsNoTracking().Where(p => ids.Contains(p.Id))
            .Include(p => p.Offers).Include(p => p.Reviews).AsSplitQuery().ToListAsync(ct);
        var lookup = rows.ToDictionary(p => p.Id);
        return ids.Where(lookup.ContainsKey).Select(id => Card(lookup[id])).ToArray();
    }

    private IQueryable<Product> Filter(ProductQuery q)
    {
        AppValidation.Must(q.MinPrice is null || q.MinPrice >= 0, "Min price must not be negative.");
        AppValidation.Must(q.MaxPrice is null || q.MaxPrice >= 0, "Max price must not be negative.");
        AppValidation.Must(q.MinRating is null || q.MinRating is >= 1 and <= 5, "Rating filter must be 1-5.");
        if (q.Platform.HasValue) AppValidation.Must(Enum.IsDefined(q.Platform.Value), "Platform must be PS4 or PS5.");
        if (q.Capacity.HasValue) AppValidation.Must(q.Capacity is >= 1 and <= 10, "Invalid capacity.");
        var p = Public(db);
        if (!string.IsNullOrWhiteSpace(q.Q))
        {
            var search = q.Q.Trim();
            AppValidation.Must(search.Length <= 120, "Search text is too long.");
            // PostgreSQL ILIKE equivalent via case folding; SQL LIKE is fully parameterized by EF.
            p = p.Where(x => x.Title.ToLower().Contains(search.ToLower()) || x.ShortDescription.ToLower().Contains(search.ToLower()));
        }
        if (q.CategoryId.HasValue) p = p.Where(x => x.ProductCategories.Any(c => c.CategoryId == q.CategoryId.Value));
        if (q.Platform.HasValue || q.Capacity.HasValue || q.MinPrice.HasValue || q.MaxPrice.HasValue || q.DiscountedOnly || q.InStockOnly)
        {
            p = p.Where(x => x.Offers.Any(o => o.IsActive &&
                (!q.Platform.HasValue || o.Platform == q.Platform.Value) &&
                (!q.Capacity.HasValue || o.Capacity == q.Capacity.Value) &&
                (!q.DiscountedOnly || o.DiscountPercent > 0) &&
                (!q.InStockOnly || o.StockQuantity > 0) &&
                (!q.MinPrice.HasValue || o.BasePrice * (100 - o.DiscountPercent) / 100 >= q.MinPrice.Value) &&
                (!q.MaxPrice.HasValue || o.BasePrice * (100 - o.DiscountPercent) / 100 <= q.MaxPrice.Value)));
        }
        if (q.MinRating.HasValue) p = p.Where(x => x.Reviews.Any() && x.Reviews.Average(r => (decimal)r.Rating) >= q.MinRating.Value);
        return p;
    }

    private static IQueryable<Product> Sort(IQueryable<Product> query, string? key) => (key?.ToLowerInvariant()) switch
    {
        "recently-added" => query.OrderByDescending(x => x.PublishedAt ?? x.CreatedAt).ThenBy(x => x.Title),
        "price-asc" => query.OrderBy(x => x.Offers.Where(o => o.IsActive && o.StockQuantity > 0)
            .Min(o => (decimal?)(o.BasePrice * (100 - o.DiscountPercent) / 100)) ?? decimal.MaxValue).ThenBy(x => x.Title),
        "price-desc" => query.OrderByDescending(x => x.Offers.Where(o => o.IsActive && o.StockQuantity > 0)
            .Min(o => (decimal?)(o.BasePrice * (100 - o.DiscountPercent) / 100)) ?? -1m).ThenBy(x => x.Title),
        "biggest-discount" => query.OrderByDescending(x => x.Offers.Where(o => o.IsActive && o.StockQuantity > 0)
            .Max(o => (decimal?)o.DiscountPercent) ?? 0m).ThenBy(x => x.Title),
        "highest-rated" => query.OrderByDescending(x => ((x.Reviews.Sum(r => (double?)r.Rating) ?? 0d) + 20d) /
            (x.Reviews.Count + 5d)).ThenByDescending(x => x.Reviews.Count).ThenBy(x => x.Title),
        "best-selling" => query.OrderByDescending(x => x.OrderItems.Where(i => i.Order.Status == OrderStatus.Paid)
            .Sum(i => (int?)i.Quantity) ?? 0).ThenBy(x => x.Title),
        _ => query.OrderByDescending(x => x.ReleaseDate).ThenBy(x => x.Title)
    };

    public async Task<PageResult<ProductCardDto>> SearchAsync(ProductQuery q, CancellationToken ct)
    {
        var page = AppValidation.Page(q.Page);
        var size = AppValidation.Limit(q.PageSize);
        var query = Filter(q);
        var total = await query.CountAsync(ct);
        var ids = await Sort(query, q.Sort).Select(p => p.Id).Skip((page - 1) * size).Take(size).ToListAsync(ct);
        return new PageResult<ProductCardDto>(await CardsByIdsAsync(ids, ct), page, size, total);
    }

    public async Task<ProductDetailDto> DetailAsync(Guid id, bool admin, CancellationToken ct)
    {
        var query = db.Products.AsNoTracking().Where(p => p.Id == id);
        if (!admin) query = query.Where(p => p.IsPublished);
        var product = await query.Include(p => p.Images).Include(p => p.Offers).Include(p => p.Reviews)
            .Include(p => p.ProductCategories).ThenInclude(pc => pc.Category).AsSplitQuery().SingleOrDefaultAsync(ct);
        AppValidation.Must(product is not null, "Game not found.", 404);
        return new ProductDetailDto(Card(product!), product!.ContentHtml,
            product.Images.OrderBy(i => i.SortOrder).Select(i => i.ImageUrl).ToArray(),
            product.Offers.OrderBy(o => o.Platform).ThenBy(o => o.Capacity)
                .Select(o => Offer(o, admin)).ToArray(),
            product.ProductCategories.Select(pc => new CategoryDto(pc.Category.Id, pc.Category.Name, pc.Category.Slug)).ToArray());
    }

    public async Task<FilterOptionsDto> OptionsAsync(CancellationToken ct)
    {
        var categories = await db.Categories.AsNoTracking().OrderBy(x => x.Name)
            .Select(x => new CategoryDto(x.Id, x.Name, x.Slug)).ToListAsync(ct);
        var offers = await db.ProductOffers.AsNoTracking().Where(x => x.IsActive && x.Product.IsPublished)
            .Select(x => new { x.Platform, x.Capacity, x.BasePrice, x.DiscountPercent }).ToListAsync(ct);
        var prices = offers.Select(x => Pricing.Calculate(x.BasePrice, x.DiscountPercent)).ToArray();
        return new FilterOptionsDto(categories, offers.Select(x => x.Platform).Distinct().Order().ToArray(),
            offers.Select(x => x.Capacity).Distinct().Order().ToArray(),
            prices.Length == 0 ? null : prices.Min(), prices.Length == 0 ? null : prices.Max());
    }

    public Task<List<CategoryDto>> CategoriesAsync(CancellationToken ct) => db.Categories.AsNoTracking()
        .OrderBy(c => c.Name).Select(c => new CategoryDto(c.Id, c.Name, c.Slug)).ToListAsync(ct);

    public Task<IReadOnlyList<ProductCardDto>> NewReleasesAsync(int limit, CancellationToken ct)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        return CardsAsync(Public(db).Where(x => x.ReleaseDate <= today).OrderByDescending(x => x.ReleaseDate), limit, ct);
    }
    public Task<IReadOnlyList<ProductCardDto>> RecentlyAddedAsync(int limit, CancellationToken ct) =>
        CardsAsync(Public(db).OrderByDescending(x => x.PublishedAt ?? x.CreatedAt), limit, ct);
    public Task<IReadOnlyList<ProductCardDto>> DiscountedAsync(int limit, CancellationToken ct) =>
        CardsAsync(Public(db).Where(x => x.Offers.Any(o => o.IsActive && o.StockQuantity > 0 && o.DiscountPercent > 0))
            .OrderByDescending(x => x.PublishedAt ?? x.CreatedAt), limit, ct);
    public Task<IReadOnlyList<ProductCardDto>> BiggestDiscountsAsync(int limit, CancellationToken ct) =>
        CardsAsync(Public(db).Where(x => x.Offers.Any(o => o.IsActive && o.StockQuantity > 0 && o.DiscountPercent > 0))
            .OrderByDescending(x => x.Offers.Where(o => o.IsActive && o.StockQuantity > 0)
                .Max(o => (decimal?)o.DiscountPercent) ?? 0m), limit, ct);
    public Task<IReadOnlyList<ProductCardDto>> TopRatedAsync(int limit, CancellationToken ct) =>
        CardsAsync(Sort(Public(db).Where(x => x.Reviews.Any()), "highest-rated"), limit, ct);
    public Task<IReadOnlyList<ProductCardDto>> BestSellersAsync(int limit, CancellationToken ct) =>
        CardsAsync(Public(db).Where(x => x.OrderItems.Any(i => i.Order.Status == OrderStatus.Paid))
            .OrderByDescending(x => x.OrderItems.Where(i => i.Order.Status == OrderStatus.Paid)
                .Sum(i => (int?)i.Quantity) ?? 0), limit, ct);
    public Task<IReadOnlyList<ProductCardDto>> FeaturedAsync(int limit, CancellationToken ct) =>
        CardsAsync(Public(db).Where(x => x.IsFeatured).OrderByDescending(x => x.PublishedAt ?? x.CreatedAt), limit, ct);

    public async Task<HomeDto> HomeAsync(int limit, CancellationToken ct) => new(
        await NewReleasesAsync(limit, ct), await RecentlyAddedAsync(limit, ct),
        await DiscountedAsync(limit, ct), await BiggestDiscountsAsync(limit, ct),
        await TopRatedAsync(limit, ct), await BestSellersAsync(limit, ct), await FeaturedAsync(limit, ct));

    public async Task<PageResult<ReviewDto>> ReviewsAsync(Guid productId, int page, int pageSize, CancellationToken ct)
    {
        var query = db.ProductReviews.AsNoTracking().Where(x => x.ProductId == productId && x.Product.IsPublished);
        var total = await query.CountAsync(ct);
        var p = AppValidation.Page(page);
        var s = AppValidation.Limit(pageSize);
        var items = await query.OrderByDescending(x => x.CreatedAt).Skip((p - 1) * s).Take(s)
            .Select(x => new ReviewDto(x.Id, x.UserId, ((x.User.FirstName ?? "") + " " + (x.User.LastName ?? "")).Trim(),
                x.Rating, x.Comment, x.CreatedAt)).ToListAsync(ct);
        return new PageResult<ReviewDto>(items, p, s, total);
    }

    public async Task<ReviewDto> SubmitReviewAsync(User user, Guid productId, ReviewInput input, bool update, CancellationToken ct)
    {
        AppValidation.CheckReview(input);
        AppValidation.Must(await db.Products.AnyAsync(x => x.Id == productId && x.IsPublished, ct), "Game not found.", 404);
        var review = await db.ProductReviews.FirstOrDefaultAsync(x => x.ProductId == productId && x.UserId == user.Id, ct);
        AppValidation.Must(update ? review is not null : review is null,
            update ? "You have not reviewed this game." : "You have already reviewed this game.", update ? 404 : 409);
        if (review is null)
        {
            review = new ProductReview { ProductId = productId, UserId = user.Id, Rating = input.Rating, Comment = input.Comment?.Trim() ?? "" };
            db.ProductReviews.Add(review);
        }
        else
        {
            review.Rating = input.Rating;
            review.Comment = input.Comment?.Trim() ?? "";
            review.UpdatedAt = DateTimeOffset.UtcNow;
        }
        await db.SaveChangesAsync(ct);
        return new ReviewDto(review.Id, user.Id, $"{user.FirstName} {user.LastName}".Trim(), review.Rating, review.Comment, review.CreatedAt);
    }

    public async Task DeleteMyReviewAsync(User user, Guid productId, CancellationToken ct)
    {
        var review = await db.ProductReviews.FirstOrDefaultAsync(x => x.UserId == user.Id && x.ProductId == productId, ct);
        AppValidation.Must(review is not null, "Review not found.", 404);
        db.ProductReviews.Remove(review!);
        await db.SaveChangesAsync(ct);
    }
}
