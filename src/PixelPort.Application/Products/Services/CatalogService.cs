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
        var variants = product.ProductVariants;
        var available = variants.Where(x => x.StockQuantity > 0).ToArray();
        var cheapest = available.OrderBy(x => x.Price).FirstOrDefault();
        var cover = product.Images.FirstOrDefault(x => x.Type == ProductImageType.Cover);
        return new(product.Id, product.Title, product.Code, cover?.Url, product.ReleaseDate,
            variants.Select(x => x.Platform).Distinct().Order().ToArray(),
            cheapest?.BasePrice, cheapest?.Price, cheapest?.DiscountAmount, available.Length > 0, product.IsPublished);
    }

    private Task<List<Product>> LoadAsync(IQueryable<Product> query, CancellationToken ct) =>
        query.Include(x => x.ProductVariants).Include(x => x.Images)
            .Include(x => x.ProductCategories).ThenInclude(x => x.Category)
            .Include(x => x.ProductTags).ThenInclude(x => x.Tag)
            .Include(x => x.Content).AsSplitQuery().ToListAsync(ct);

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
        if (request.Platform.HasValue || request.Capacity.HasValue || request.MinPrice.HasValue || request.MaxPrice.HasValue || request.DiscountedOnly || request.InStockOnly)
            query = query.Where(x => x.ProductVariants.Any(v =>
                (!request.Platform.HasValue || v.Platform == request.Platform) &&
                (!request.Capacity.HasValue || v.Capacity == request.Capacity) &&
                (!request.InStockOnly || v.StockQuantity > 0) &&
                (!request.DiscountedOnly || v.DiscountAmount > 0) &&
                (!request.MinPrice.HasValue || v.Price >= request.MinPrice) &&
                (!request.MaxPrice.HasValue || v.Price <= request.MaxPrice)));
        var total = await query.CountAsync(ct);
        query = request.Sort?.ToLowerInvariant() switch
        {
            "price-asc" => query.OrderBy(x => x.ProductVariants.Min(v => (decimal?)v.Price)),
            "price-desc" => query.OrderByDescending(x => x.ProductVariants.Max(v => (decimal?)v.Price)),
            "recently-added" => query.OrderByDescending(x => x.CreatedAt),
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
        return new(Card(p), p.Content?.ContentJson ?? "{}", p.Content?.SchemaVersion ?? 1,
            p.Images.OrderBy(x => x.SortOrder).Select(x => new ProductImageDto(x.Id, x.Url, x.Type, x.SortOrder)).ToArray(),
            p.ProductVariants.OrderBy(x => x.Platform).ThenBy(x => x.Capacity)
                .Select(x => new ProductVariantDto(x.Id, x.Platform, x.Capacity, x.BasePrice, x.DiscountAmount, x.Price, x.StockQuantity)).ToArray(),
            p.ProductCategories.Select(x => new CategoryDto(x.Category.Id, x.Category.Name, x.Category.Code)).ToArray(),
            p.ProductTags.Select(x => new TagDto(x.Tag.Id, x.Tag.Title, x.Tag.Code)).ToArray());
    }

    public Task<List<CategoryDto>> CategoriesAsync(CancellationToken ct) =>
        db.Categories.AsNoTracking().OrderBy(x => x.Name).Select(x => new CategoryDto(x.Id, x.Name, x.Code)).ToListAsync(ct);

    public Task<List<TagDto>> TagsAsync(CancellationToken ct) =>
        db.Tags.AsNoTracking().Where(x => x.IsActive).OrderBy(x => x.Title).Select(x => new TagDto(x.Id, x.Title, x.Code)).ToListAsync(ct);

    public async Task<FilterOptionsDto> OptionsAsync(CancellationToken ct)
    {
        var variants = await db.ProductVariants.AsNoTracking().Where(x => x.Product.IsPublished).ToListAsync(ct);
        return new(await CategoriesAsync(ct), variants.Select(x => x.Platform).Distinct().Order().ToArray(),
            variants.Select(x => x.Capacity).Distinct().Order().ToArray(),
            variants.Count == 0 ? null : variants.Min(x => x.Price),
            variants.Count == 0 ? null : variants.Max(x => x.Price));
    }

    public async Task<HomeDto> HomeAsync(int limit, CancellationToken ct)
    {
        var size = AppValidation.PageSize(limit);
        var all = Products();
        async Task<IReadOnlyList<ProductCardDto>> Cards(IQueryable<Product> query) =>
            (await LoadAsync(query.Take(size), ct)).Select(Card).ToArray();
        var releases = await Cards(all.Where(x => x.ReleaseDate <= DateOnly.FromDateTime(DateTime.UtcNow)).OrderByDescending(x => x.ReleaseDate));
        var recent = await Cards(all.OrderByDescending(x => x.PublishedAt ?? x.CreatedAt));
        var discounted = await Cards(all.Where(x => x.ProductVariants.Any(v => v.DiscountAmount > 0 && v.StockQuantity > 0)).OrderByDescending(x => x.CreatedAt));
        var biggest = await Cards(all.OrderByDescending(x => x.ProductVariants.Max(v => (decimal?)v.DiscountAmount)));
        var bestSellers = await Cards(all.OrderByDescending(x => x.ProductVariants.Sum(v => v.StockQuantity)));
        return new(releases, recent, discounted, biggest, bestSellers);
    }
}