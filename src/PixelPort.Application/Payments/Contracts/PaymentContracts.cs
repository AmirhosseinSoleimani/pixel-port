using PixelPort.Domain.Enums;
using PixelPort.Application.Orders.Contracts;

namespace PixelPort.Application.Payments.Contracts;

public sealed record SimulatePaymentRequest(Guid OrderId);

public sealed record PaymentDto(
    Guid Id,
    Guid OrderId,
    decimal Amount,
    PaymentStatus Status,
    string? Gateway,
    string? GatewayReferenceId,
    DateTimeOffset CreatedAt,
    DateTimeOffset PaidAt)
{
    public DateTimeOffset CompletedAt => PaidAt;
    public string Provider => Gateway ?? "Demo";
}

public sealed record PaymentResultDto(OrderDto Order, PaymentDto Payment);
