using System.Data;
using Microsoft.EntityFrameworkCore;
using PixelPort.Application.Abstractions.Persistence;
using PixelPort.Application.Common.Models;
using PixelPort.Application.Common.Validation;
using PixelPort.Application.Orders.Contracts;
using PixelPort.Application.Payments.Contracts;
using PixelPort.Domain.Enums;
using PixelPort.Domain.Orders;
using PixelPort.Domain.Payments;
using PixelPort.Domain.Products;
using PixelPort.Domain.Users;

namespace PixelPort.Application.Payments.Services;

public sealed class PaymentService(IStoreDb db)
{
    private static PaymentDto Map(Payment payment) => new(payment.Id, payment.OrderId, payment.Amount,
        payment.Status, payment.Gateway, payment.GatewayReferenceId, payment.CreatedAt, payment.PaitAt);

    private static OrderDto MapOrder(Order order)
    {
        var items = order.Items.Select(x => new OrderLineDto(x.Id, x.ProductVariantId, x.ProductVariant.Product.Title,
            x.ProductVariant.Product.Images.FirstOrDefault(i => i.Type == ProductImageType.Cover)?.Url,
            x.Platform, x.CapacityType, x.Quantity, x.UnitBasePrice, x.UnitDiscountAmount, x.UnitPrice, x.TotalPrice)).ToArray();
        return new(order.Id, order.OrderNumber, order.Status, order.TotlaAmount, order.CreatedAt, order.UpdatedAt, items);
    }

    public async Task<PaymentResultDto> SimulateAsync(User user, Guid orderId, CancellationToken ct)
    {
        AppValidation.Must(orderId != Guid.Empty, "OrderId is required.");
        await Task.Delay(TimeSpan.FromSeconds(2), ct);

        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        var order = await db.Orders.FromSqlInterpolated($"SELECT * FROM \"Orders\" WHERE \"Id\" = {orderId} FOR UPDATE")
            .SingleOrDefaultAsync(ct);
        AppValidation.Must(order is not null && order.UserId == user.Id, "Order not found.", 404);
        AppValidation.Must(order!.Status != OrderStatus.Cancelled, "Order was cancelled.", 409);

        var existing = await db.Payments.FirstOrDefaultAsync(x => x.OrderId == order.Id && x.Status == PaymentStatus.Succeeded, ct);
        if (existing is not null)
        {
            await tx.CommitAsync(ct);
            var paidOrder = await db.Orders.Include(x => x.Items).ThenInclude(x => x.ProductVariant)
                .ThenInclude(x => x.Product).ThenInclude(x => x.Images).SingleAsync(x => x.Id == order.Id, ct);
            return new(MapOrder(paidOrder), Map(existing));
        }

        AppValidation.Must(order.Status == OrderStatus.PendingPayment, "Order cannot be paid in its current state.", 409);
        var items = await db.OrderItems.Where(x => x.OrderId == order.Id).ToListAsync(ct);
        AppValidation.Must(items.Count > 0, "Order has no items.", 409);
        foreach (var item in items)
        {
            var changed = await db.ProductVariants.Where(x => x.Id == item.ProductVariantId && x.StockQuantity >= item.Quantity)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.StockQuantity, x => x.StockQuantity - item.Quantity), ct);
            AppValidation.Must(changed == 1, "Insufficient stock.", 409);
        }

        order.Status = OrderStatus.Completed;
        order.UpdatedAt = DateTimeOffset.UtcNow;
        var payment = new Payment
        {
            OrderId = order.Id,
            Amount = items.Sum(x => x.TotalPrice),
            Status = PaymentStatus.Succeeded,
            Gateway = "Demo",
            GatewayReferenceId = Guid.NewGuid().ToString("N"),
            PaitAt = DateTimeOffset.UtcNow
        };
        db.Payments.Add(payment);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        var resultOrder = await db.Orders.Include(x => x.Items).ThenInclude(x => x.ProductVariant)
            .ThenInclude(x => x.Product).ThenInclude(x => x.Images).SingleAsync(x => x.Id == order.Id, ct);
        return new(MapOrder(resultOrder), Map(payment));
    }

    public async Task<PageResult<PaymentDto>> HistoryAsync(User user, bool admin, int page, int pageSize, CancellationToken ct)
    {
        var query = db.Payments.AsNoTracking();
        if (!admin) query = query.Where(x => x.Order.UserId == user.Id);
        var total = await query.CountAsync(ct);
        var p = AppValidation.Page(page);
        var size = AppValidation.PageSize(pageSize);
        var rows = await query.OrderByDescending(x => x.CreatedAt).Skip((p - 1) * size).Take(size).ToListAsync(ct);
        return new(rows.Select(Map).ToArray(), p, size, total);
    }
}
