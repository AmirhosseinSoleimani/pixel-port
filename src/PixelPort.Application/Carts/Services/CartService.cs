using Microsoft.EntityFrameworkCore;
using PixelPort.Application.Abstractions.Persistence;
using PixelPort.Application.Common.Errors;
using PixelPort.Application.Common.Models;
using PixelPort.Application.Common.Pricing;
using PixelPort.Application.Common.Validation;
using PixelPort.Application.Carts.Contracts;
using PixelPort.Application.Users.Contracts;
using PixelPort.Domain.Carts;
using PixelPort.Domain.Products;
using PixelPort.Domain.Users;

namespace PixelPort.Application.Carts.Services;

public sealed class CartService(IStoreDb db)
{
    public async Task<CartDto> GetAsync(User user, CancellationToken ct)
    {
        var cart = await db.Carts.Include(x => x.Items).ThenInclude(x => x.ProductVariant)
            .ThenInclude(x => x.Product).ThenInclude(x => x.Images)
            .SingleOrDefaultAsync(x => x.UserId == user.Id, ct);
        if (cart is null) return new([], 0m);

        var lines = cart.Items.Select(item =>
        {
            var variant = item.ProductVariant;
            var cover = variant.Product.Images.FirstOrDefault(x => x.Type == PixelPort.Domain.Enums.ProductImageType.Cover);
            return new CartLineDto(item.Id, variant.Id, variant.ProductId, variant.Product.Title, cover?.Url,
                variant.Platform, variant.Capacity, item.Quantity, variant.BasePrice, variant.DiscountAmount,
                Pricing.Calculate(variant.BasePrice, variant.DiscountAmount),
                Pricing.Calculate(variant.BasePrice, variant.DiscountAmount) * item.Quantity, variant.StockQuantity);
        }).ToArray();
        return new(lines, lines.Sum(x => x.LineTotal));
    }

    public async Task<CartDto> AddAsync(User user, AddCartItemRequest request, CancellationToken ct)
    {
        AppValidation.Must(request.ProductVariantId != Guid.Empty && request.Quantity is >= 1 and <= 10, "Invalid cart item.");
        var variant = await db.ProductVariants.Include(x => x.Product)
            .SingleOrDefaultAsync(x => x.Id == request.ProductVariantId && x.Product.IsPublished, ct);
        AppValidation.Must(variant is not null, "Product variant not available.", 404);
        AppValidation.Must(variant!.StockQuantity >= request.Quantity, "Requested quantity exceeds available stock.", 409);

        var cart = await db.Carts.Include(x => x.Items).SingleOrDefaultAsync(x => x.UserId == user.Id, ct);
        if (cart is null)
        {
            cart = new Cart { UserId = user.Id };
            db.Carts.Add(cart);
        }

        var line = cart.Items.SingleOrDefault(x => x.ProductVariantId == variant.Id);
        if (line is null) cart.Items.Add(new CartItem { CartId = cart.Id, ProductVariantId = variant.Id, Quantity = request.Quantity });
        else
        {
            AppValidation.Must(line.Quantity + request.Quantity <= 10 && line.Quantity + request.Quantity <= variant.StockQuantity,
                "Requested quantity exceeds available stock.", 409);
            line.Quantity += request.Quantity;
        }

        cart.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(ct);
        return await GetAsync(user, ct);
    }

    public async Task<CartDto> UpdateAsync(User user, Guid itemId, UpdateCartItemRequest request, CancellationToken ct)
    {
        AppValidation.Must(request.Quantity is >= 1 and <= 10, "Quantity must be between 1 and 10.");
        var line = await db.CartItems.Include(x => x.Cart).Include(x => x.ProductVariant)
            .FirstOrDefaultAsync(x => x.Id == itemId && x.Cart.UserId == user.Id, ct);
        AppValidation.Must(line is not null, "Cart item not found.", 404);
        AppValidation.Must(line!.ProductVariant.StockQuantity >= request.Quantity, "Not enough stock.", 409);
        line.Quantity = request.Quantity;
        line.Cart.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(ct);
        return await GetAsync(user, ct);
    }

    public async Task RemoveAsync(User user, Guid itemId, CancellationToken ct)
    {
        var line = await db.CartItems.Include(x => x.Cart)
            .SingleOrDefaultAsync(x => x.Id == itemId && x.Cart.UserId == user.Id, ct);
        AppValidation.Must(line is not null, "Cart item not found.", 404);
        db.CartItems.Remove(line!);
        await db.SaveChangesAsync(ct);
    }
}