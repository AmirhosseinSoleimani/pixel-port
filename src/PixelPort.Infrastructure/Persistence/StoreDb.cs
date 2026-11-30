using Microsoft.EntityFrameworkCore;
using PixelPort.Domain;
using PixelPort.Domain.Carts;
using PixelPort.Domain.Orders;
using PixelPort.Domain.Payments;
using PixelPort.Domain.Products;
using PixelPort.Domain.Users;
using CartItemEntity = PixelPort.Domain.User.CartItem;
using UserEntity = PixelPort.Domain.Users.User;

namespace PixelPort.Infrastructure.Persistence;

public sealed class StoreDb(DbContextOptions<StoreDb> options) : DbContext(options)
{
    public DbSet<UserEntity> Users => Set<UserEntity>();
    public DbSet<UserSession> UserSessions => Set<UserSession>();
    public DbSet<OtpSession> OtpSessions => Set<OtpSession>();
    public DbSet<Role> Roles => Set<Role>();
    public DbSet<UserRole> UserRoles => Set<UserRole>();

    public DbSet<Product> Products => Set<Product>();
    public DbSet<ProductContent> ProductContents => Set<ProductContent>();
    public DbSet<ProductImage> ProductImages => Set<ProductImage>();
    public DbSet<ProductVariant> ProductVariants => Set<ProductVariant>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<ProductCategory> ProductCategories => Set<ProductCategory>();
    public DbSet<Tag> Tags => Set<Tag>();
    public DbSet<ProductTag> ProductTags => Set<ProductTag>();

    public DbSet<Cart> Carts => Set<Cart>();
    public DbSet<CartItemEntity> CartItems => Set<CartItemEntity>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<OrderItem> OrderItems => Set<OrderItem>();
    public DbSet<Payment> Payments => Set<Payment>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(StoreDb).Assembly);
    }
}