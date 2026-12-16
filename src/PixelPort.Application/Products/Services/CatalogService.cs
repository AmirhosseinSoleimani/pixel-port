using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using PixelPort.Application.Abstractions.Persistence;
using PixelPort.Application.Common.Errors;
using PixelPort.Application.Common.Models;
using PixelPort.Application.Common.Validation;
using PixelPort.Application.Products.Contracts;
using PixelPort.Domain;
using PixelPort.Domain.Enums;
using PixelPort.Domain.Products;

namespace PixelPort.Application.Products.Services;

public sealed class CatalogService(IStoreDb db)
{
    private IQueryable<Product> Products(bool includeUnpublished = false) =>
        db.Products.AsNoTracking().Where(x => includeUnpublished || x.IsPublished);

    private static ProductCardDto Card(Product product)
    {
        var variants = product.ProductVariants.ToArray();
        var available = variants.Where(x => x.StockQuantity > 0).ToArray();
        var cheapest = variants.OrderBy(x => x.Price).FirstOrDefault();
        var cover = product.Images.FirstOrDefault(x => x.Type == ProductImageType.Cover);
        var plainText = Regex.Replace(product.Content?.ContentJson ?? string.Empty, "<[^>]+>", " ").Trim();
        var shortDescription = plainText.Length <= 220 ? plainText : plainText[..220];
        var discountPercent = cheapest is { BasePrice: > 0 }
            ? decimal.Round(cheapest.DiscountAmount * 100m / cheapest.BasePrice, 2)
            : 0m;

        return new(
            product.Id,
            product.Title,
            product.Code,
            cover?.Url,
            product.ReleaseDate,
            variants.Select(x => x.Platform).Distinct().Order().ToArray(),
            cheapest?.BasePrice,
            cheapest?.Price,
            cheapest?.DiscountAmount,
            discountPercent,
            available.Length > 0,
            product.IsPublished,
            string.IsNullOrWhiteSpace(shortDescription) ? null : shortDescription,
            null,
            0);
    }

    private Task<List<Product>> LoadAsync(IQueryable<Product> query, CancellationToken ct) =>
        query.Include(x => x.ProductVariants)
            .Include(x => x.Images)
            .Include(x => x.ProductCategories).ThenInclude(x => x.Category)
            .Include(x => x.ProductTags).ThenInclude(x => x.Tag)
            .Include(x => x.Content)
            .AsSplitQuery()
            .ToListAsync(ct);

    public async Task<PageResult<ProductCardDto>> SearchAsync(ProductQuery request, CancellationToken ct)
    {
        AppValidation.Must(request.MinPrice is null || request.MinPrice >= 0, "Minimum price cannot be negative.");
        AppValidation.Must(request.MaxPrice is null || request.MaxPrice >= 0, "Maximum price cannot be negative.");
        AppValidation.Must(!request.MinPrice.HasValue || !request.MaxPrice.HasValue || request.MinPrice <= request.MaxPrice, "Invalid price range.");

        var query = Products(request.IncludeUnpublished);
        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim();
            AppValidation.Must(term.Length <= 120, "Search term is too long.");
            query = query.Where(x => x.Title.ToLower().Contains(term.ToLower()) || x.Code.ToLower().Contains(term.ToLower()));
        }

        if (request.CategoryId.HasValue)
            query = query.Where(x => x.ProductCategories.Any(c => c.CategoryId == request.CategoryId));

        if (request.Platform.HasValue || request.Capacity.HasValue || request.MinPrice.HasValue ||
            request.MaxPrice.HasValue || request.DiscountedOnly || request.InStockOnly)
        {
            query = query.Where(x => x.ProductVariants.Any(v =>
                (!request.Platform.HasValue || v.Platform == request.Platform) &&
                (!request.Capacity.HasValue || v.Capacity == request.Capacity) &&
                (!request.InStockOnly || v.StockQuantity > 0) &&
                (!request.DiscountedOnly || v.DiscountAmount > 0) &&
                (!request.MinPrice.HasValue || v.Price >= request.MinPrice) &&
                (!request.MaxPrice.HasValue || v.Price <= request.MaxPrice)));
        }

        var total = await query.CountAsync(ct);
        query = request.Sort?.ToLowerInvariant() switch
        {
            "price-asc" => query.OrderBy(x => x.ProductVariants.Min(v => (decimal?)v.Price)),
            "price-desc" => query.OrderByDescending(x => x.ProductVariants.Max(v => (decimal?)v.Price)),
            "recently-added" => query.OrderByDescending(x => x.PublishedAt ?? x.CreatedAt),
            "biggest-discount" => query.OrderByDescending(x => x.ProductVariants.Max(v => (decimal?)v.DiscountAmount)),
            _ => query.OrderByDescending(x => x.ReleaseDate).ThenBy(x => x.Title)
        };

        var page = AppValidation.Page(request.Page);
        var size = AppValidation.PageSize(request.PageSize);
        var rows = await LoadAsync(query.Skip((page - 1) * size).Take(size), ct);
        return new(rows.Select(Card).ToArray(), page, size, total);
    }

    public async Task<ProductDetailDto> DetailAsync(Guid id, bool admin, CancellationToken ct)
    {
        var product = (await LoadAsync(Products(admin).Where(x => x.Id == id), ct)).SingleOrDefault();
        AppValidation.Must(product is not null, "Product not found.", 404);
        var p = product!;

        return new(
            Card(p),
            p.Content?.ContentJson ?? "<p>No detailed description has been added yet.</p>",
            p.Content?.SchemaVersion ?? 1,
            p.Images.Where(x => x.Type == ProductImageType.Gallery).OrderBy(x => x.SortOrder).Select(x => x.Url).ToArray(),
            p.ProductVariants.OrderBy(x => x.Platform).ThenBy(x => x.Capacity)
                .Select(x => new ProductVariantDto(
                    x.Id,
                    x.Platform,
                    x.Capacity,
                    x.BasePrice,
                    x.DiscountAmount,
                    x.Price,
                    x.BasePrice == 0 ? 0 : decimal.Round(x.DiscountAmount * 100m / x.BasePrice, 2),
                    x.StockQuantity,
                    true)).ToArray(),
            p.ProductCategories.Select(x => new CategoryDto(x.Category.Id, x.Category.Name, x.Category.Code)).ToArray(),
            p.ProductTags.Select(x => new TagDto(x.Tag.Id, x.Tag.Title, x.Tag.Code, x.Tag.IsHomeSection, x.Tag.SortOrder)).ToArray());
    }

    public Task<List<CategoryDto>> CategoriesAsync(CancellationToken ct) =>
        db.Categories.AsNoTracking().OrderBy(x => x.Name)
            .Select(x => new CategoryDto(x.Id, x.Name, x.Code)).ToListAsync(ct);

    public Task<List<TagDto>> TagsAsync(bool includeInactive, CancellationToken ct)
    {
        var query = db.Tags.AsNoTracking();
        if (!includeInactive) query = query.Where(x => x.IsActive);
        return query.OrderBy(x => x.SortOrder).ThenBy(x => x.Title)
            .Select(x => new TagDto(x.Id, x.Title, x.Code, x.IsHomeSection, x.SortOrder)).ToListAsync(ct);
    }

    public async Task<FilterOptionsDto> OptionsAsync(CancellationToken ct)
    {
        var variants = await db.ProductVariants.AsNoTracking().Where(x => x.Product.IsPublished).ToListAsync(ct);
        return new(
            await CategoriesAsync(ct),
            variants.Select(x => x.Platform).Distinct().Order().ToArray(),
            variants.Select(x => x.Capacity).Distinct().Order().ToArray(),
            variants.Count == 0 ? null : variants.Min(x => x.Price),
            variants.Count == 0 ? null : variants.Max(x => x.Price));
    }

    public async Task<HomeDto> HomeAsync(int limit, CancellationToken ct)
    {
        var size = AppValidation.PageSize(limit);

        async Task<IReadOnlyList<ProductCardDto>> CardsForTag(string code)
        {
            var tagId = await db.Tags.AsNoTracking()
                .Where(x => x.IsActive && x.IsHomeSection && x.Code == code)
                .Select(x => (Guid?)x.Id)
                .SingleOrDefaultAsync(ct);

            if (!tagId.HasValue) return [];

            var ids = await db.ProductTags.AsNoTracking()
                .Where(x => x.TagId == tagId.Value && x.Product.IsPublished)
                .OrderBy(x => x.SortOrder)
                .Select(x => x.ProductId)
                .Take(size)
                .ToListAsync(ct);

            if (ids.Count == 0) return [];

            var products = await LoadAsync(Products().Where(x => ids.Contains(x.Id)), ct);
            var lookup = products.ToDictionary(x => x.Id);
            return ids.Where(lookup.ContainsKey).Select(id => Card(lookup[id])).ToArray();
        }

        var newReleases = await CardsForTag("new-releases");
        var recentlyAdded = await CardsForTag("recently-added");
        var discounted = await CardsForTag("discounted");
        var biggestDiscounts = await CardsForTag("biggest-discounts");
        var popular = await CardsForTag("popular");
        var mostViewed = await CardsForTag("most-viewed");
        var featured = await CardsForTag("featured");

        return new(newReleases, recentlyAdded, discounted, biggestDiscounts, popular, mostViewed, featured);
    }
}
