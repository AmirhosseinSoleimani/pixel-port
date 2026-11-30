using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using PixelPort.Domain;

namespace PixelPort.Application;

public sealed class AdminService(IStoreDb db, CatalogService catalog, CommerceService commerce)
{
    private static readonly Regex SlugPattern = new(@"^[a-z0-9]+(?:-[a-z0-9]+)*$", RegexOptions.Compiled);

    private static string ValidSlug(string? text)
    {
        var slug = (text ?? "").Trim().ToLowerInvariant();
        AppValidation.Must(slug.Length is >= 2 and <= 120 && SlugPattern.IsMatch(slug), "Slug must contain lowercase Latin letters, digits and dashes.");
        return slug;
    }

    public async Task<ProductDetailDto> SaveProductAsync(Guid? id, ProductUpsertRequest input, CancellationToken ct)
    {
        var title = (input.Title ?? "").Trim();
        AppValidation.Must(title.Length is >= 2 and <= 180, "Title must be 2-180 characters.");
        AppValidation.Must((input.ShortDescription?.Length ?? 0) <= 1000, "Short description is too long.");
        AppValidation.Must(input.ReleaseDate.Year >= 1980, "ReleaseDate is invalid.");
        var slug = ValidSlug(input.Slug);
        AppValidation.Must(!await db.Products.AnyAsync(p => p.Slug == slug && (!id.HasValue || p.Id != id.Value), ct),
            "Game slug already exists.", 409);
        var cover = (input.CoverImageUrl ?? "").Trim();
        if (cover.Length > 0) AppValidation.Must(cover.StartsWith("/covers/", StringComparison.Ordinal)
            || cover.StartsWith("/assets/", StringComparison.Ordinal) || HtmlCleaner.SafeImageUrl(cover), "Invalid cover URL.");
        var distinctCategories = (input.CategoryIds ?? []).Distinct().ToArray();
        if (distinctCategories.Length != 0)
        {
            var actual = await db.Categories.CountAsync(c => distinctCategories.Contains(c.Id), ct);
            AppValidation.Must(actual == distinctCategories.Length, "One or more categories do not exist.");
        }
        Product product;
        if (id.HasValue)
        {
            product = await db.Products.Include(p => p.ProductCategories).SingleOrDefaultAsync(p => p.Id == id, ct)
                ?? throw new AppException(404, "Game not found.");
            // Change only differences: deleting/reinserting the same composite key in one
            // DbContext would otherwise cause an EF Core identity-map conflict.
            foreach (var existingCategory in product.ProductCategories.Where(x => !distinctCategories.Contains(x.CategoryId)).ToArray())
            {
                db.ProductCategories.Remove(existingCategory);
                product.ProductCategories.Remove(existingCategory);
            }
        }
        else
        {
            product = new Product { Title = title, Slug = slug };
            db.Products.Add(product);
        }
        product.Title = title;
        product.Slug = slug;
        product.ShortDescription = input.ShortDescription?.Trim() ?? "";
        product.ContentHtml = HtmlCleaner.Clean(input.ContentHtml);
        if (cover.Length != 0) product.CoverImageUrl = cover;
        product.ReleaseDate = input.ReleaseDate;
        product.IsPublished = input.IsPublished;
        product.IsFeatured = input.IsFeatured;
        if (input.IsPublished && product.PublishedAt is null) product.PublishedAt = DateTimeOffset.UtcNow;
        product.UpdatedAt = DateTimeOffset.UtcNow;
        foreach (var categoryId in distinctCategories.Where(cat => !product.ProductCategories.Any(pc => pc.CategoryId == cat)))
            product.ProductCategories.Add(new ProductCategory { ProductId = product.Id, CategoryId = categoryId });
        await db.SaveChangesAsync(ct);
        return await catalog.DetailAsync(product.Id, true, ct);
    }

    public async Task DeleteProductAsync(Guid id, CancellationToken ct)
    {
        // Soft-delete preserves paid orders and historical purchase records.
        var count = await db.Products.Where(p => p.Id == id)
            .ExecuteUpdateAsync(s => s.SetProperty(p => p.IsPublished, false).SetProperty(p => p.IsFeatured, false), ct);
        AppValidation.Must(count == 1, "Game not found.", 404);
    }

    public async Task<PageResult<ProductCardDto>> ProductsAsync(int page, int size, CancellationToken ct)
    {
        var p = AppValidation.Page(page);
        var s = AppValidation.Limit(size);
        var query = db.Products.AsNoTracking();
        var total = await query.CountAsync(ct);
        var ids = await query.OrderByDescending(x => x.UpdatedAt).Select(x => x.Id)
            .Skip((p - 1) * s).Take(s).ToListAsync(ct);
        return new PageResult<ProductCardDto>(await catalog.CardsByIdsAsync(ids, ct), p, s, total);
    }

    public async Task<OfferDto> AddOfferAsync(Guid productId, OfferUpsertRequest input, CancellationToken ct)
    {
        AppValidation.CheckOffer(input);
        AppValidation.Must(await db.Products.AnyAsync(p => p.Id == productId, ct), "Game not found.", 404);
        AppValidation.Must(!await db.ProductOffers.AnyAsync(o => o.ProductId == productId && o.Platform == input.Platform
            && o.Capacity == input.Capacity, ct), "Offer already exists for platform and capacity.", 409);
        var offer = new ProductOffer { ProductId = productId, Platform = input.Platform, Capacity = input.Capacity,
            BasePrice = input.BasePrice, DiscountPercent = input.DiscountPercent,
            StockQuantity = input.StockQuantity, IsActive = input.IsActive,
            DemoAccessInformation = input.DemoAccessInformation?.Trim() };
        db.ProductOffers.Add(offer);
        await db.SaveChangesAsync(ct);
        return CatalogService.Offer(offer, true);
    }

    public async Task<OfferDto> UpdateOfferAsync(Guid id, OfferUpsertRequest input, CancellationToken ct)
    {
        AppValidation.CheckOffer(input);
        var offer = await db.ProductOffers.SingleOrDefaultAsync(o => o.Id == id, ct);
        AppValidation.Must(offer is not null, "Offer not found.", 404);
        AppValidation.Must(!await db.ProductOffers.AnyAsync(o => o.Id != id && o.ProductId == offer!.ProductId
            && o.Platform == input.Platform && o.Capacity == input.Capacity, ct), "Offer already exists for platform and capacity.", 409);
        offer!.Platform = input.Platform;
        offer.Capacity = input.Capacity;
        offer.BasePrice = input.BasePrice;
        offer.DiscountPercent = input.DiscountPercent;
        offer.StockQuantity = input.StockQuantity;
        offer.DemoAccessInformation = input.DemoAccessInformation?.Trim();
        offer.IsActive = input.IsActive;
        await db.SaveChangesAsync(ct);
        return CatalogService.Offer(offer, true);
    }

    public async Task DeleteOfferAsync(Guid id, CancellationToken ct)
    {
        var updated = await db.ProductOffers.Where(x => x.Id == id)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.IsActive, false), ct);
        AppValidation.Must(updated == 1, "Offer not found.", 404);
    }

    public async Task<CategoryDto> SaveCategoryAsync(Guid? id, CategoryUpsertRequest input, CancellationToken ct)
    {
        var name = (input.Name ?? "").Trim();
        AppValidation.Must(name.Length is >= 2 and <= 100, "Category name must be 2-100 characters.");
        var slug = ValidSlug(input.Slug);
        AppValidation.Must(!await db.Categories.AnyAsync(x => x.Slug == slug && (!id.HasValue || x.Id != id.Value), ct),
            "Category slug already exists.", 409);
        Category category;
        if (id.HasValue) category = await db.Categories.FirstOrDefaultAsync(x => x.Id == id.Value, ct)
            ?? throw new AppException(404, "Category not found.");
        else { category = new Category { Name = name, Slug = slug }; db.Categories.Add(category); }
        category.Name = name;
        category.Slug = slug;
        await db.SaveChangesAsync(ct);
        return new CategoryDto(category.Id, category.Name, category.Slug);
    }

    public async Task DeleteCategoryAsync(Guid id, CancellationToken ct)
    {
        AppValidation.Must(!await db.ProductCategories.AnyAsync(x => x.CategoryId == id, ct),
            "Category is used by games. Remove these assignments first.", 409);
        var deleted = await db.Categories.Where(x => x.Id == id).ExecuteDeleteAsync(ct);
        AppValidation.Must(deleted == 1, "Category not found.", 404);
    }

    public async Task<PageResult<AdminUserDto>> UsersAsync(int page, int size, CancellationToken ct)
    {
        var p = AppValidation.Page(page);
        var s = AppValidation.Limit(size);
        var total = await db.Users.CountAsync(ct);
        var users = await db.Users.AsNoTracking().OrderByDescending(x => x.CreatedAt).Skip((p - 1) * s).Take(s)
            .Select(x => new AdminUserDto(x.Id, x.PhoneNumber, x.FirstName, x.LastName,
                x.Email, x.Role, x.CreatedAt)).ToListAsync(ct);
        return new PageResult<AdminUserDto>(users, p, s, total);
    }

    public async Task<PageResult<OrderDto>> OrdersAsync(OrderStatus? status, DateTimeOffset? from, DateTimeOffset? to,
        int page, int size, CancellationToken ct)
    {
        var p = AppValidation.Page(page);
        var s = AppValidation.Limit(size);
        var query = db.Orders.AsNoTracking();
        if (status.HasValue) query = query.Where(o => o.Status == status.Value);
        if (from.HasValue) query = query.Where(o => o.CreatedAt >= from.Value);
        if (to.HasValue) query = query.Where(o => o.CreatedAt <= to.Value);
        var total = await query.CountAsync(ct);
        var orders = await query.OrderByDescending(x => x.CreatedAt).Skip((p - 1) * s).Take(s)
            .Include(x => x.Items).ThenInclude(x => x.Product).AsSplitQuery().ToListAsync(ct);
        return new PageResult<OrderDto>(orders.Select(CommerceService.MapOrder).ToArray(), p, s, total);
    }

    public async Task<PageResult<ReviewDto>> ReviewsAsync(int page, int size, CancellationToken ct)
    {
        var p = AppValidation.Page(page);
        var s = AppValidation.Limit(size);
        var total = await db.ProductReviews.CountAsync(ct);
        var reviews = await db.ProductReviews.AsNoTracking().OrderByDescending(x => x.CreatedAt)
            .Skip((p - 1) * s).Take(s)
            .Select(x => new ReviewDto(x.Id, x.UserId, x.User.FirstName ?? x.User.PhoneNumber,
                x.Rating, x.Comment, x.CreatedAt)).ToListAsync(ct);
        return new PageResult<ReviewDto>(reviews, p, s, total);
    }

    public async Task DeleteReviewAsync(Guid id, CancellationToken ct)
    {
        var count = await db.ProductReviews.Where(x => x.Id == id).ExecuteDeleteAsync(ct);
        AppValidation.Must(count == 1, "Review not found.", 404);
    }

    public async Task<AdminDashboardDto> DashboardAsync(CancellationToken ct)
    {
        var users = await db.Users.CountAsync(ct);
        var products = await db.Products.CountAsync(ct);
        var paid = await db.Orders.CountAsync(x => x.Status == OrderStatus.Paid, ct);
        var revenue = await db.PaymentTransactions.Where(x => x.Status == PaymentStatus.Successful)
            .SumAsync(x => (decimal?)x.Amount, ct) ?? 0m;
        var payments = await db.PaymentTransactions.CountAsync(x => x.Status == PaymentStatus.Successful, ct);
        var sold = await db.OrderItems.Where(x => x.Order.Status == OrderStatus.Paid)
            .SumAsync(x => (int?)x.Quantity, ct) ?? 0;
        var low = await db.ProductOffers.CountAsync(x => x.IsActive && x.StockQuantity <= 2, ct);
        var recent = await commerce.OrdersAsync(null, 1, 5, ct);
        return new AdminDashboardDto(users, products, paid, revenue, payments, sold, low,
            await catalog.BestSellersAsync(5, ct), recent.Items);
    }
}
