using PixelPort.Application.Orders.Contracts;
using PixelPort.Application.Products.Contracts;

namespace PixelPort.Application.Administration.Contracts;

public sealed record AdminDashboardDto(
    int TotalUsers,
    int TotalProducts,
    int TotalPaidOrders,
    decimal TotalRevenue,
    int TotalSuccessfulPayments,
    int TotalSoldItems,
    int LowStockVariants,
    IReadOnlyList<ProductCardDto> BestSellingProducts,
    IReadOnlyList<OrderDto> RecentOrders)
{
    public int LowStockOffers => LowStockVariants;
}
