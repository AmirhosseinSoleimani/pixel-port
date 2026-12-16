using Microsoft.EntityFrameworkCore;
using PixelPort.Application.Abstractions.Persistence;
using PixelPort.Application.Common.Errors;
using PixelPort.Application.Common.Security;
using PixelPort.Application.Common.Validation;
using PixelPort.Application.Products.Contracts;
using PixelPort.Domain;
using PixelPort.Domain.Enums;
using PixelPort.Domain.Products;

namespace PixelPort.Application.Products.Services;

public sealed class ProductManagementService(IStoreDb db, CatalogService catalog)
{
    public async Task<ProductDetailDto> SaveAsync(Guid? id, ProductUpsertRequest request, CancellationToken ct)
    {
        var title = request.Title.Trim();
        var code = request.Code.Trim();
        AppValidation.Must(title.Length is >= 2 and <= 180, "Title must be 2-180 characters.");
        AppValidation.Must(code.Length is >= 2 and <= 120, "Code must be 2-120 characters.");
        AppValidation.Must(request.ContentSchemaVersion > 0, "Content schema version must be positive.");
        AppValidation.Must(!await db.Products.AnyAsync(x => x.Code == code && (!id.HasValue || x.Id != id), ct),
            "Product code already exists.", 409);

        var categoryIds = (request.CategoryIds ?? []).Distinct().ToArray();
        var tagIds = (request.TagIds ?? []).Distinct().ToArray();
        AppValidation.Must(await db.Categories.CountAsync(x => categoryIds.Contains(x.Id), ct) == categoryIds.Length,
            "One or more categories do not exist.");
        AppValidation.Must(await db.Tags.CountAsync(x => tagIds.Contains(x.Id) && x.IsActive, ct) == tagIds.Length,
            "One or more tags do not exist.");

        Product product;
        if (id.HasValue)
        {
            product = await db.Products
                .Include(x => x.ProductCategories)
                .Include(x => x.ProductTags)
                .Include(x => x.Images)
                .SingleOrDefaultAsync(x => x.Id == id, ct)
                ?? throw new AppException(404, "Product not found.");
        }
        else
        {
            product = new Product { Title = title, Code = code };
            db.Products.Add(product);
        }

        product.Title = title;
        product.Code = code;
        product.IsPublished = request.IsPublished;
        product.ReleaseDate = request.ReleaseDate;
        product.UpdatedAt = DateTimeOffset.UtcNow;
        if (request.IsPublished && product.PublishedAt is null)
            product.PublishedAt = DateTimeOffset.UtcNow;

        foreach (var old in product.ProductCategories.Where(x => !categoryIds.Contains(x.CategoryId)).ToArray())
        {
            db.ProductCategories.Remove(old);
            product.ProductCategories.Remove(old);
        }

        foreach (var categoryId in categoryIds.Where(x => product.ProductCategories.All(pc => pc.CategoryId != x)))
            product.ProductCategories.Add(new ProductCategory { ProductId = product.Id, CategoryId = categoryId });

        foreach (var old in product.ProductTags.Where(x => !tagIds.Contains(x.TagId)).ToArray())
        {
            db.ProductTags.Remove(old);
            product.ProductTags.Remove(old);
        }

        foreach (var tagId in tagIds.Where(x => product.ProductTags.All(pt => pt.TagId != x)))
            product.ProductTags.Add(new ProductTag { ProductId = product.Id, TagId = tagId });

        if (request.ContentJson is not null)
        {
            var content = HtmlCleaner.Clean(request.ContentJson);
            if (product.Content is null)
            {
                product.Content = new ProductContent
                {
                    ProductId = product.Id,
                    ContentJson = content,
                    SchemaVersion = request.ContentSchemaVersion,
                    UpdatedAt = DateTimeOffset.UtcNow
                };
            }
            else
            {
                product.Content.ContentJson = content;
                product.Content.SchemaVersion = request.ContentSchemaVersion;
                product.Content.UpdatedAt = DateTimeOffset.UtcNow;
            }
        }

        if (!string.IsNullOrWhiteSpace(request.CoverImageUrl))
        {
            var coverUrl = request.CoverImageUrl.Trim();
            var validUrl = coverUrl.StartsWith("/covers/", StringComparison.OrdinalIgnoreCase)
                || coverUrl.StartsWith("/uploads/", StringComparison.OrdinalIgnoreCase)
                || (Uri.TryCreate(coverUrl, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps);
            AppValidation.Must(validUrl, "Cover image must be an HTTPS URL or a local /covers/ or /uploads/ path.");

            var cover = product.Images.FirstOrDefault(x => x.Type == ProductImageType.Cover);
            if (cover is null)
                product.Images.Add(new ProductImage { ProductId = product.Id, Url = coverUrl, Type = ProductImageType.Cover, SortOrder = 0 });
            else
                cover.Url = coverUrl;
        }

        await db.SaveChangesAsync(ct);
        return await catalog.DetailAsync(product.Id, true, ct);
    }

    public async Task<ProductVariantDto> SaveVariantAsync(Guid productId, Guid? variantId, ProductVariantUpsertRequest request, CancellationToken ct)
    {
        AppValidation.Must(request.BasePrice >= 0 && request.DiscountAmount >= 0 && request.DiscountAmount <= request.BasePrice,
            "Invalid variant price or discount.");
        AppValidation.Must(Enum.IsDefined(request.Platform) && Enum.IsDefined(request.Capacity),
            "Invalid platform or capacity.");
        AppValidation.Must(await db.Products.AnyAsync(x => x.Id == productId, ct), "Product not found.", 404);

        ProductVariant variant;
        if (variantId.HasValue)
        {
            variant = await db.ProductVariants.SingleOrDefaultAsync(x => x.Id == variantId && x.ProductId == productId, ct)
                ?? throw new AppException(404, "Product variant not found.");
        }
        else
        {
            AppValidation.Must(!await db.ProductVariants.AnyAsync(x =>
                    x.ProductId == productId && x.Platform == request.Platform && x.Capacity == request.Capacity, ct),
                "A variant already exists for this platform and capacity.", 409);
            variant = new ProductVariant { ProductId = productId };
            db.ProductVariants.Add(variant);
        }

        variant.Platform = request.Platform;
        variant.Capacity = request.Capacity;
        variant.BasePrice = request.BasePrice;
        variant.DiscountAmount = request.DiscountAmount;
        variant.StockQuantity = variant.Id == Guid.Empty
            ? 0
            : await db.DigitalLicenses.CountAsync(x => x.ProductVariantId == variant.Id && x.OrderItemId == null, ct);

        await db.SaveChangesAsync(ct);
        return new(
            variant.Id,
            variant.Platform,
            variant.Capacity,
            variant.BasePrice,
            variant.DiscountAmount,
            variant.Price,
            variant.BasePrice == 0 ? 0 : decimal.Round(variant.DiscountAmount * 100m / variant.BasePrice, 2),
            variant.StockQuantity,
            true);
    }

    public async Task DeleteVariantAsync(Guid productId, Guid variantId, CancellationToken ct)
    {
        var variant = await db.ProductVariants.SingleOrDefaultAsync(x => x.Id == variantId && x.ProductId == productId, ct);
        AppValidation.Must(variant is not null, "Product variant not found.", 404);
        AppValidation.Must(!await db.OrderItems.AnyAsync(x => x.ProductVariantId == variantId, ct)
            && !await db.DigitalLicenses.AnyAsync(x => x.ProductVariantId == variantId, ct),
            "A variant with inventory or purchase history cannot be deleted.", 409);
        db.ProductVariants.Remove(variant!);
        await db.SaveChangesAsync(ct);
    }

    public async Task DeleteAsync(Guid id, CancellationToken ct)
    {
        var product = await db.Products.SingleOrDefaultAsync(x => x.Id == id, ct);
        AppValidation.Must(product is not null, "Product not found.", 404);
        product!.IsPublished = false;
        product.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(ct);
    }
}
