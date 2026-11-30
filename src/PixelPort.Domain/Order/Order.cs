using PixelPort.Domain.Enums;
using PixelPort.Domain.Payments;
using PixelPort.Domain.Users;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;


namespace PixelPort.Domain.Orders;

public sealed class Order
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId {  get; set; }
    public User User = null!;
    public required string OrderNumber { get; set; }
    public OrderStatus Status { get; set; } = OrderStatus.PendingPayment;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
    public List<OrderItem> Items = [];
    public decimal TotlaAmount => Items.Sum(x => x.TotalPrice);
    public List<Payment> Payments { get; set; } = [];

}
