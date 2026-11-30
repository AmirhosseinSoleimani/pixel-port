using Microsoft.EntityFrameworkCore;
using PixelPort.Application;
using PixelPort.Domain;
using PixelPort.Domain.Products;

namespace PixelPort.Infrastructure.Persistence;

public sealed class StoreDb(DbContextOptions<StoreDb> options) : DbContext(options), IStoreDb
{
    public DbSet<User> Users => Set<User>();
    public DbSet<OtpSession> OtpSessions => Set<OtpSession>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<ProductImage> ProductImages => Set<ProductImage>();
    public DbSet<ProductOffer> ProductOffers => Set<ProductOffer>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<ProductCategory> ProductCategories => Set<ProductCategory>();
    public DbSet<CartItem> CartItems => Set<CartItem>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<OrderItem> OrderItems => Set<OrderItem>();
    public DbSet<PaymentTransaction> PaymentTransactions => Set<PaymentTransaction>();
    public DbSet<ProductReview> ProductReviews => Set<ProductReview>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        base.OnModelCreating(b);
        b.Entity<User>(e =>
        {
            e.ToTable("Users");
            e.HasKey(x => x.Id);
            e.Property(x => x.PhoneNumber).HasMaxLength(20).IsRequired();
            e.Property(x => x.FirstName).HasMaxLength(100);
            e.Property(x => x.LastName).HasMaxLength(100);
            e.Property(x => x.Email).HasMaxLength(254);
            e.Property(x => x.Gender).HasMaxLength(30);
            e.HasIndex(x => x.PhoneNumber).IsUnique();
            e.HasIndex(x => x.SessionId).IsUnique();
        });
        b.Entity<OtpSession>(e =>
        {
            e.ToTable("OtpSessions");
            e.HasKey(x => x.Id);
            e.Property(x => x.PhoneNumber).IsRequired().HasMaxLength(20);
            e.Property(x => x.Code).IsRequired().HasMaxLength(10);
            e.HasIndex(x => new { x.PhoneNumber, x.CreatedAt });
        });
        b.Entity<Product>(e =>
        {
            e.ToTable("Products");
            e.HasKey(x => x.Id);
            e.Property(x => x.Title).IsRequired().HasMaxLength(180);
            e.Property(x => x.Slug).IsRequired().HasMaxLength(120);
            e.Property(x => x.ShortDescription).HasMaxLength(1000);
            e.Property(x => x.CoverImageUrl).HasMaxLength(2048);
            e.HasIndex(x => x.Slug).IsUnique();
            e.HasIndex(x => x.ReleaseDate);
            e.HasIndex(x => x.PublishedAt);
            e.HasIndex(x => new { x.IsPublished, x.IsFeatured });
        });
        b.Entity<ProductImage>(e =>
        {
            e.ToTable("ProductImages");
            e.HasKey(x => x.Id);
            e.Property(x => x.ImageUrl).IsRequired().HasMaxLength(2048);
            e.HasOne(x => x.Product).WithMany(x => x.Images).HasForeignKey(x => x.ProductId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(x => new { x.ProductId, x.SortOrder });
        });
        b.Entity<Category>(e =>
        {
            e.ToTable("Categories");
            e.HasKey(x => x.Id);
            e.Property(x => x.Name).IsRequired().HasMaxLength(100);
            e.Property(x => x.Slug).IsRequired().HasMaxLength(120);
            e.HasIndex(x => x.Slug).IsUnique();
        });
        b.Entity<ProductCategory>(e =>
        {
            e.ToTable("ProductCategories");
            e.HasKey(x => new { x.ProductId, x.CategoryId });
            e.HasOne(x => x.Product).WithMany(x => x.ProductCategories).HasForeignKey(x => x.ProductId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Category).WithMany(x => x.ProductCategories).HasForeignKey(x => x.CategoryId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => x.CategoryId);
        });
        b.Entity<ProductOffer>(e =>
        {
            e.ToTable("ProductOffers", t =>
            {
                t.HasCheckConstraint("CK_Offer_Price", "\"BasePrice\" >= 0");
                t.HasCheckConstraint("CK_Offer_Discount", "\"DiscountPercent\" >= 0 AND \"DiscountPercent\" <= 100");
                t.HasCheckConstraint("CK_Offer_Stock", "\"StockQuantity\" >= 0");
                t.HasCheckConstraint("CK_Offer_Capacity", "\"Capacity\" >= 1 AND \"Capacity\" <= 10");
            });
            e.HasKey(x => x.Id);
            e.Property(x => x.BasePrice).HasPrecision(18, 2);
            e.Property(x => x.DiscountPercent).HasPrecision(5, 2);
            e.Property(x => x.DemoAccessInformation).HasMaxLength(500);
            e.HasOne(x => x.Product).WithMany(x => x.Offers).HasForeignKey(x => x.ProductId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.ProductId, x.Platform, x.Capacity }).IsUnique();
            e.HasIndex(x => new { x.IsActive, x.StockQuantity });
        });
        b.Entity<CartItem>(e =>
        {
            e.ToTable("CartItems", t => t.HasCheckConstraint("CK_Cart_Quantity", "\"Quantity\" > 0 AND \"Quantity\" <= 10"));
            e.HasKey(x => x.Id);
            e.HasOne(x => x.User).WithMany(x => x.CartItems).HasForeignKey(x => x.UserId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.ProductOffer).WithMany().HasForeignKey(x => x.ProductOfferId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.UserId, x.ProductOfferId }).IsUnique();
        });
        b.Entity<Order>(e =>
        {
            e.ToTable("Orders");
            e.HasKey(x => x.Id);
            e.Property(x => x.OrderNumber).IsRequired().HasMaxLength(50);
            e.Property(x => x.TotalAmount).HasPrecision(18, 2);
            e.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => x.OrderNumber).IsUnique();
            e.HasIndex(x => new { x.UserId, x.Status, x.CreatedAt });
        });
        b.Entity<OrderItem>(e =>
        {
            e.ToTable("OrderItems", t =>
            {
                t.HasCheckConstraint("CK_OrderItem_Quantity", "\"Quantity\" > 0");
                t.HasCheckConstraint("CK_OrderItem_Price", "\"UnitBasePrice\" >= 0 AND \"UnitFinalPrice\" >= 0");
            });
            e.HasKey(x => x.Id);
            e.Property(x => x.ProductTitleSnapshot).IsRequired().HasMaxLength(180);
            e.Property(x => x.UnitBasePrice).HasPrecision(18, 2);
            e.Property(x => x.DiscountPercent).HasPrecision(5, 2);
            e.Property(x => x.UnitFinalPrice).HasPrecision(18, 2);
            e.HasOne(x => x.Order).WithMany(x => x.Items).HasForeignKey(x => x.OrderId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Product).WithMany(x => x.OrderItems).HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.ProductOffer).WithMany().HasForeignKey(x => x.ProductOfferId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => x.OrderId);
            e.HasIndex(x => x.ProductId);
            e.HasIndex(x => x.ProductOfferId);
        });
        b.Entity<PaymentTransaction>(e =>
        {
            e.ToTable("PaymentTransactions");
            e.HasKey(x => x.Id);
            e.Property(x => x.Amount).HasPrecision(18, 2);
            e.Property(x => x.Provider).HasMaxLength(50).IsRequired();
            e.HasOne(x => x.Order).WithOne(x => x.Payment).HasForeignKey<PaymentTransaction>(x => x.OrderId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => x.OrderId).IsUnique();
            e.HasIndex(x => new { x.Status, x.CompletedAt });
        });
        b.Entity<ProductReview>(e =>
        {
            e.ToTable("ProductReviews", t => t.HasCheckConstraint("CK_Review_Rating", "\"Rating\" >= 1 AND \"Rating\" <= 5"));
            e.HasKey(x => x.Id);
            e.Property(x => x.Comment).HasMaxLength(1500);
            e.HasOne(x => x.Product).WithMany(x => x.Reviews).HasForeignKey(x => x.ProductId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.ProductId, x.UserId }).IsUnique();
        });
    }
}
