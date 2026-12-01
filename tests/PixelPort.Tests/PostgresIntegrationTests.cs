using Microsoft.EntityFrameworkCore;
using PixelPort.Domain.Carts;
using PixelPort.Domain.Orders;
using PixelPort.Domain.Payments;
using PixelPort.Domain.Products;
using PixelPort.Domain.Users;
using PixelPort.Infrastructure.Persistence;
using Xunit;

namespace PixelPort.Tests;

public sealed class PersistenceModelTests
{
    [Fact]
    public void StoreDb_Contains_All_Domain_Entity_Sets()
    {
        var options = new DbContextOptionsBuilder<StoreDb>()
            .UseSqlite("Data Source=:memory:")
            .Options;

        using var db = new StoreDb(options);
        var entityTypes = db.Model.GetEntityTypes().Select(x => x.ClrType).ToHashSet();

        Assert.Contains(typeof(User), entityTypes);
        Assert.Contains(typeof(UserSession), entityTypes);
        Assert.Contains(typeof(OtpSession), entityTypes);
        Assert.Contains(typeof(Role), entityTypes);
        Assert.Contains(typeof(UserRole), entityTypes);
        Assert.Contains(typeof(Product), entityTypes);
        Assert.Contains(typeof(ProductContent), entityTypes);
        Assert.Contains(typeof(ProductImage), entityTypes);
        Assert.Contains(typeof(ProductVariant), entityTypes);
        Assert.Contains(typeof(Category), entityTypes);
        Assert.Contains(typeof(ProductCategory), entityTypes);
        Assert.Contains(typeof(Tag), entityTypes);
        Assert.Contains(typeof(ProductTag), entityTypes);
        Assert.Contains(typeof(Cart), entityTypes);
        Assert.Contains(typeof(CartItem), entityTypes);
        Assert.Contains(typeof(Order), entityTypes);
        Assert.Contains(typeof(OrderItem), entityTypes);
        Assert.Contains(typeof(Payment), entityTypes);
        Assert.Equal(18, entityTypes.Count);
    }
}
