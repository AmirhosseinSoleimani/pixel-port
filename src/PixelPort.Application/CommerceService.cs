using System.Data;
using Microsoft.EntityFrameworkCore;
using PixelPort.Domain;

namespace PixelPort.Application;

public sealed class CommerceService(IStoreDb db)
{
    private async Task<List<CartItem>> ItemsAsync(Guid userId, CancellationToken ct) =>
        await db.CartItems.Where(x => x.UserId == userId).Include(x => x.ProductOffer)
            .ThenInclude(x => x.Product).AsSplitQuery().ToListAsync(ct);

    public async Task<CartDto> CartAsync(User user, CancellationToken ct)
    {
        var items = await ItemsAsync(user.Id, ct);
        var lines = items.Select(i =>
        {
            var o = i.ProductOffer;
            var price = Pricing.Calculate(o.BasePrice, o.DiscountPercent);
            return new CartLineDto(i.Id, o.Id, o.ProductId, o.Product.Title, o.Product.CoverImageUrl,
                o.Platform, o.Capacity, i.Quantity, o.BasePrice, o.DiscountPercent, price,
                price * i.Quantity, o.IsActive && o.Product.IsPublished ? o.StockQuantity : 0);
        }).ToArray();
        return new CartDto(lines, lines.Sum(x => x.LineTotal), Pricing.Currency);
    }

    public async Task<CartDto> AddCartAsync(User user, AddCartItemRequest request, CancellationToken ct)
    {
        AppValidation.Must(request.ProductOfferId != Guid.Empty && request.Quantity is >= 1 and <= 10, "Invalid cart item.");
        var offer = await db.ProductOffers.Include(x => x.Product).SingleOrDefaultAsync(x => x.Id == request.ProductOfferId, ct);
        AppValidation.Must(offer is not null && offer.IsActive && offer.Product.IsPublished, "Offer not available.", 404);
        var current = await db.CartItems.FirstOrDefaultAsync(x => x.UserId == user.Id && x.ProductOfferId == offer!.Id, ct);
        var newQty = (current?.Quantity ?? 0) + request.Quantity;
        AppValidation.Must(newQty <= 10 && newQty <= offer!.StockQuantity, "Requested quantity exceeds available stock.", 409);
        if (current is null) db.CartItems.Add(new CartItem { UserId = user.Id, ProductOfferId = offer!.Id, Quantity = request.Quantity });
        else current.Quantity = newQty;
        await db.SaveChangesAsync(ct);
        return await CartAsync(user, ct);
    }

    public async Task<CartDto> UpdateCartAsync(User user, Guid id, UpdateCartItemRequest request, CancellationToken ct)
    {
        AppValidation.Must(request.Quantity is >= 1 and <= 10, "Quantity must be between 1 and 10.");
        var line = await db.CartItems.Include(x => x.ProductOffer).ThenInclude(x => x.Product)
            .FirstOrDefaultAsync(x => x.Id == id && x.UserId == user.Id, ct);
        AppValidation.Must(line is not null, "Cart item not found.", 404);
        AppValidation.Must(line!.ProductOffer.IsActive && line.ProductOffer.Product.IsPublished
            && line.ProductOffer.StockQuantity >= request.Quantity, "Not enough stock.", 409);
        line.Quantity = request.Quantity;
        await db.SaveChangesAsync(ct);
        return await CartAsync(user, ct);
    }

    public async Task DeleteCartAsync(User user, Guid id, CancellationToken ct)
    {
        var deleted = await db.CartItems.Where(x => x.Id == id && x.UserId == user.Id).ExecuteDeleteAsync(ct);
        AppValidation.Must(deleted != 0, "Cart item not found.", 404);
    }

    public async Task<OrderDto> CheckoutAsync(User user, CancellationToken ct)
    {
        AppValidation.Must(AppValidation.ProfileComplete(user), "Complete your first name, last name and email before checkout.", 409);
        var cart = await ItemsAsync(user.Id, ct);
        AppValidation.Must(cart.Count > 0, "Your cart is empty.");
        foreach (var item in cart)
        {
            var offer = item.ProductOffer;
            AppValidation.Must(offer.IsActive && offer.Product.IsPublished && item.Quantity > 0
                && offer.StockQuantity >= item.Quantity, $"Offer for {offer.Product.Title} is unavailable or out of stock.", 409);
        }
        var order = new Order
        {
            UserId = user.Id,
            OrderNumber = $"PP-{DateTime.UtcNow:yyyyMMdd}-{Guid.NewGuid().ToString("N")[..8].ToUpperInvariant()}",
            Items = cart.Select(item =>
            {
                var o = item.ProductOffer;
                return new OrderItem
                {
                    ProductId = o.ProductId, ProductOfferId = o.Id, Product = o.Product,
                    ProductTitleSnapshot = o.Product.Title, Platform = o.Platform, Capacity = o.Capacity,
                    Quantity = item.Quantity, UnitBasePrice = o.BasePrice, DiscountPercent = o.DiscountPercent,
                    UnitFinalPrice = Pricing.Calculate(o.BasePrice, o.DiscountPercent)
                };
            }).ToList()
        };
        order.TotalAmount = order.Items.Sum(x => x.UnitFinalPrice * x.Quantity);
        db.Orders.Add(order);
        await db.SaveChangesAsync(ct);
        return await OrderAsync(user.Id, order.Id, ct);
    }

    public static PaymentDto MapPayment(PaymentTransaction p) => new(p.Id, p.OrderId, p.Amount,
        Pricing.Currency, p.Status, p.Provider, p.CompletedAt);

    public static OrderDto MapOrder(Order order)
    {
        var items = order.Items.Select(i => new OrderLineDto(i.Id, i.ProductId,
            i.ProductTitleSnapshot, i.Product?.CoverImageUrl ?? "/assets/default-cover.svg", i.Platform, i.Capacity,
            i.Quantity, i.UnitBasePrice, i.DiscountPercent, i.UnitFinalPrice, i.Quantity * i.UnitFinalPrice)).ToArray();
        return new OrderDto(order.Id, order.OrderNumber, order.Status, order.TotalAmount, Pricing.Currency,
            order.CreatedAt, order.PaidAt, items);
    }

    public async Task<OrderDto> OrderAsync(Guid userId, Guid id, CancellationToken ct)
    {
        var order = await db.Orders.AsNoTracking().Include(o => o.Items).ThenInclude(i => i.Product)
            .AsSplitQuery().SingleOrDefaultAsync(o => o.Id == id && o.UserId == userId, ct);
        AppValidation.Must(order is not null, "Order not found.", 404);
        return MapOrder(order!);
    }

    public async Task<PageResult<OrderDto>> OrdersAsync(Guid? userId, int page, int size, CancellationToken ct)
    {
        var p = AppValidation.Page(page);
        var s = AppValidation.Limit(size);
        var query = db.Orders.AsNoTracking();
        if (userId.HasValue) query = query.Where(x => x.UserId == userId.Value);
        var total = await query.CountAsync(ct);
        var orders = await query.OrderByDescending(x => x.CreatedAt).Skip((p - 1) * s).Take(s)
            .Include(o => o.Items).ThenInclude(i => i.Product).AsSplitQuery().ToListAsync(ct);
        return new PageResult<OrderDto>(orders.Select(MapOrder).ToArray(), p, s, total);
    }

    public async Task<PageResult<PaymentDto>> PaymentsAsync(Guid? userId, int page, int size, CancellationToken ct)
    {
        var p = AppValidation.Page(page);
        var s = AppValidation.Limit(size);
        var query = db.PaymentTransactions.AsNoTracking();
        if (userId.HasValue) query = query.Where(x => x.Order.UserId == userId.Value);
        var total = await query.CountAsync(ct);
        var items = await query.OrderByDescending(x => x.CompletedAt).Skip((p - 1) * s).Take(s)
            .Select(x => new PaymentDto(x.Id, x.OrderId, x.Amount, Pricing.Currency,
                x.Status, x.Provider, x.CompletedAt)).ToListAsync(ct);
        return new PageResult<PaymentDto>(items, p, s, total);
    }

    public async Task<PaymentResultDto> SimulateAsync(User user, Guid orderId, CancellationToken ct)
    {
        AppValidation.Must(orderId != Guid.Empty, "OrderId is required.");
        // No DB transaction stays open during the simulated gateway latency.
        var exists = await db.Orders.AsNoTracking().AnyAsync(o => o.Id == orderId && o.UserId == user.Id, ct);
        AppValidation.Must(exists, "Order not found.", 404);
        await Task.Delay(TimeSpan.FromSeconds(2), ct);

        // Explicit row lock serializes repeated payment submissions for the same order on PostgreSQL.
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        var order = await db.Orders.FromSqlInterpolated($"SELECT * FROM \"Orders\" WHERE \"Id\" = {orderId} FOR UPDATE")
            .SingleOrDefaultAsync(ct);
        AppValidation.Must(order is not null && order.UserId == user.Id, "Order not found.", 404);
        AppValidation.Must(order!.Status != OrderStatus.Cancelled, "This order was cancelled.", 409);
        if (order.Status == OrderStatus.Paid)
        {
            var existing = await db.PaymentTransactions.AsNoTracking().SingleAsync(x => x.OrderId == order.Id, ct);
            await tx.CommitAsync(ct);
            return new PaymentResultDto(await OrderAsync(user.Id, order.Id, ct), MapPayment(existing));
        }
        var lines = await db.OrderItems.Where(x => x.OrderId == order.Id).OrderBy(x => x.ProductOfferId).ToListAsync(ct);
        AppValidation.Must(lines.Count > 0, "Order has no items.", 409);
        foreach (var line in lines)
        {
            // Atomic conditional UPDATE prevents overselling even when different orders compete for one offer.
            var changed = await db.ProductOffers.Where(o => o.Id == line.ProductOfferId && o.IsActive
                && o.StockQuantity >= line.Quantity && o.Product.IsPublished)
                .ExecuteUpdateAsync(s => s.SetProperty(o => o.StockQuantity, o => o.StockQuantity - line.Quantity), ct);
            AppValidation.Must(changed == 1, $"Insufficient stock for {line.ProductTitleSnapshot}.", 409);
        }
        order.Status = OrderStatus.Paid;
        order.PaidAt = DateTimeOffset.UtcNow;
        var payment = new PaymentTransaction { OrderId = order.Id, Amount = order.TotalAmount, Status = PaymentStatus.Successful };
        db.PaymentTransactions.Add(payment);
        // Cart is cleared only after payment succeeds, and only for purchased offer IDs.
        var offerIds = lines.Select(l => l.ProductOfferId).ToArray();
        await db.CartItems.Where(c => c.UserId == user.Id && offerIds.Contains(c.ProductOfferId)).ExecuteDeleteAsync(ct);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return new PaymentResultDto(await OrderAsync(user.Id, order.Id, ct), MapPayment(payment));
    }

    public async Task CancelOrderAsync(User user, Guid id, CancellationToken ct)
    {
        var updated = await db.Orders.Where(o => o.Id == id && o.UserId == user.Id && o.Status == OrderStatus.Pending)
            .ExecuteUpdateAsync(s => s.SetProperty(o => o.Status, OrderStatus.Cancelled), ct);
        AppValidation.Must(updated == 1, "Order is not pending or does not exist.", 409);
    }

    public async Task<PageResult<LibraryItemDto>> LibraryAsync(User user, int page, int size, CancellationToken ct)
    {
        var p = AppValidation.Page(page);
        var s = AppValidation.Limit(size);
        var query = db.OrderItems.AsNoTracking().Where(x => x.Order.UserId == user.Id && x.Order.Status == OrderStatus.Paid);
        var total = await query.CountAsync(ct);
        var rows = await query.OrderByDescending(x => x.Order.PaidAt).Skip((p - 1) * s).Take(s)
            .Select(x => new LibraryItemDto(x.Id, x.ProductId, x.ProductTitleSnapshot, x.Product.CoverImageUrl,
                x.Platform, x.Capacity, x.Quantity, x.Order.PaidAt!.Value, x.Order.OrderNumber,
                x.Order.Status, x.ProductOffer.DemoAccessInformation ?? "Account access is not configured for this demo product.")).ToListAsync(ct);
        return new PageResult<LibraryItemDto>(rows, p, s, total);
    }

    public async Task<LibraryItemDto> LibraryItemAsync(User user, Guid itemId, CancellationToken ct)
    {
        var item = await db.OrderItems.AsNoTracking().Where(x => x.Id == itemId
            && x.Order.UserId == user.Id && x.Order.Status == OrderStatus.Paid)
            .Select(x => new LibraryItemDto(x.Id, x.ProductId, x.ProductTitleSnapshot, x.Product.CoverImageUrl,
                x.Platform, x.Capacity, x.Quantity, x.Order.PaidAt!.Value, x.Order.OrderNumber,
                x.Order.Status, x.ProductOffer.DemoAccessInformation ?? "Account access is not configured for this demo product.")).FirstOrDefaultAsync(ct);
        AppValidation.Must(item is not null, "Purchased game not found.", 404);
        return item!;
    }
}
