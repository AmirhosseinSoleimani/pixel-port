using Microsoft.Extensions.DependencyInjection;
using PixelPort.Application.Administration.Services;
using PixelPort.Application.Carts.Services;
using PixelPort.Application.Orders.Services;
using PixelPort.Application.Payments.Services;
using PixelPort.Application.Products.Services;
using PixelPort.Application.Users.Services;

namespace PixelPort.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<AuthService>();
        services.AddScoped<CatalogService>();
        services.AddScoped<ProductManagementService>();
        services.AddScoped<CartService>();
        services.AddScoped<OrderService>();
        services.AddScoped<PaymentService>();
        services.AddScoped<AdministrationService>();
        return services;
    }
}