using Microsoft.EntityFrameworkCore;
using PixelPort.Application.Abstractions.Persistence;
using PixelPort.Application.Common.Errors;
using PixelPort.Application.Common.Models;
using PixelPort.Application.Common.Validation;
using PixelPort.Application.Orders.Contracts;
using PixelPort.Application.Users.Contracts;
using PixelPort.Domain.Carts;
using PixelPort.Domain.Enums;
using PixelPort.Domain.Orders;
using PixelPort.Domain.Products;
using PixelPort.Domain.Users;

namespace PixelPort.Application.Orders.Services;

public sealed class OrderService(IStoreDb db)
{
    private static OrderDto Map(Order order)
    {
        var items = order.Items.Select(x => new OrderLineDto(
            x.Id, x.ProductVariantId, x.ProductVariant.Product.Title,
            x.ProductVariant.Product.Images.FirstOrDefault(i => i.Type == ProductImageType.Cover)?.Url,
            x.Platform, x.CapacityType, x.Quantity, x.UnitBasePrice, x.UnitDiscountAmount,
            x.UnitPrice, x.TotalPrice)).ToArray();
        return new(order.Id, order.OrderNumber, order.Status, order.TotlaAmount, order.CreatedAt, order.UpdatedAt, items);
    }

    private async Task<Order> LoadAsync(Guid userId, Guid orderId, CancellationToken ct)
    {
        var order = await db.Orders.Include(x => x.Items).ThenInclude(x => x.ProductVariant)
            .ThenInclude(x => x.Product).ThenInclude(x => x.Images)
            .SingleOrDefaultAsync(x => x.Id == orderId && x.UserId == userId, ct);
        AppValidation.Must(order is not null, "Order not found.", 404);
        return order!;
    }

    public async Task<OrderDto> CheckoutAsync(User user, CancellationToken ct)
    {
        AppValidation.Must(AppValidation.IsProfileComplete(user), "Complete your profile before checkout.", 409);
        var cart = await db.Carts.Include(x => x.Items).ThenInclude(x => x.ProductVariant)
            .ThenInclude(x => x.Product).SingleOrDefaultAsync(x => x.UserId == user.Id, ct);
        AppValidation.Must(cart is not null && cart.Items.Count > 0, "Your cart is empty.");
        foreach (var item in cart!.Items)
            AppValidation.Must(item.ProductVariant.Product.IsPublished && item.Quantity > 0
                && item.ProductVariant.StockQuantity >= item.Quantity, "A cart item is unavailable or out of stock.", 409);

        var order = new Order
        {
            UserId = user.Id,
            OrderNumber = $"PP-{DateTime.UtcNow:yyyyMMdd}-{Guid.NewGuid().ToString("N")[..8].ToUpperInvariant()}",
            Items = cart.Items.Select(item => new OrderItem
            {
                ProductVariantId = item.ProductVariantId,
                Platform = item.ProductVariant.Platform,
                CapacityType = item.ProductVariant.Capacity,
                Quantity = item.Quantity,
                UnitBasePrice = item.ProductVariant.BasePrice,
                UnitDiscountAmount = item.ProductVariant.DiscountAmount
            }).ToList()
        };
        db.Orders.Add(order);
        await db.SaveChangesAsync(ct);
        return Map(await LoadAsync(user.Id, order.Id, ct));
    }

    public async Task<OrderDto> GetAsync(User user, Guid id, CancellationToken ct) =>
        Map(await LoadAsync(user.Id, id, ct));

    public async Task<PageResult<OrderDto>> ListAsync(User user, bool admin, int page, int pageSize, CancellationToken ct)
    {
        var query = db.Orders.AsNoTracking();
        if (!admin) query = query.Where(x => x.UserId == user.Id);
        var total = await query.CountAsync(ct);
        var p = AppValidation.Page(page);
        var size = AppValidation.PageSize(pageSize);
        var rows = await query.OrderByDescending(x => x.CreatedAt).Skip((p - 1) * size).Take(size)
            .Include(x => x.Items).ThenInclude(x => x.ProductVariant).ThenInclude(x => x.Product)
            .ThenInclude(x => x.Images).AsSplitQuery().ToListAsync(ct);
        return new(rows.Select(Map).ToArray(), p, size, total);
    }

    public async Task CancelAsync(User user, Guid id, CancellationToken ct)
    {
        var count = await db.Orders.Where(x => x.Id == id && x.UserId == user.Id && x.Status == OrderStatus.PendingPayment)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.Status, OrderStatus.Cancelled)
                .SetProperty(x => x.UpdatedAt, DateTimeOffset.UtcNow), ct);
        AppValidation.Must(count == 1, "Order is not pending or does not exist.", 409);
    }
}
