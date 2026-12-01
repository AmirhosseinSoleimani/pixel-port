using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using PixelPort.Domain;
using PixelPort.Domain.Carts;
using PixelPort.Domain.Orders;
using PixelPort.Domain.Payments;
using PixelPort.Domain.Products;
using PixelPort.Domain.Users;

namespace PixelPort.Application.Abstractions.Persistence;

public interface IStoreDb
{
    DbSet<User> Users { get; }
    DbSet<UserSession> UserSessions { get; }
    DbSet<OtpSession> OtpSessions { get; }
    DbSet<Role> Roles { get; }
    DbSet<UserRole> UserRoles { get; }

    DbSet<Product> Products { get; }
    DbSet<ProductContent> ProductContents { get; }
    DbSet<ProductImage> ProductImages { get; }
    DbSet<ProductVariant> ProductVariants { get; }
    DbSet<Category> Categories { get; }
    DbSet<ProductCategory> ProductCategories { get; }
    DbSet<Tag> Tags { get; }
    DbSet<ProductTag> ProductTags { get; }

    DbSet<Cart> Carts { get; }
    DbSet<CartItem> CartItems { get; }
    DbSet<Order> Orders { get; }
    DbSet<OrderItem> OrderItems { get; }
    DbSet<Payment> Payments { get; }

    DatabaseFacade Database { get; }
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
