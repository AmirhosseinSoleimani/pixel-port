using PixelPort.Application.Common.Errors;
using PixelPort.Application.Common.Pricing;
using PixelPort.Application.Common.Validation;
using PixelPort.Domain.Users;
using Xunit;

namespace PixelPort.Tests;

public sealed class BusinessRulesTests
{
    [Theory]
    [InlineData(2000, 500, 1500)]
    [InlineData(1200, 120, 1080)]
    [InlineData(100, 100, 0)]
    [InlineData(50, 0, 50)]
    public void Pricing_Calculates_Final_Price(decimal basePrice, decimal discount, decimal expected) =>
        Assert.Equal(expected, Pricing.Calculate(basePrice, discount));

    [Theory]
    [InlineData(-1, 0)]
    [InlineData(100, -1)]
    [InlineData(100, 101)]
    public void Pricing_Rejects_Invalid_Amounts(decimal basePrice, decimal discount) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => Pricing.Calculate(basePrice, discount));

    [Fact]
    public void Validation_Throws_Application_Exception()
    {
        var exception = Assert.Throws<AppException>(() => AppValidation.Must(false, "invalid", 409));
        Assert.Equal(409, exception.StatusCode);
    }

    [Fact]
    public void Profile_Requires_Name_And_Email()
    {
        var user = new User { PhoneNumber = "+989000000011" };
        Assert.False(AppValidation.IsProfileComplete(user));
        user.FirstName = "Jane";
        user.LastName = "Doe";
        user.Email = "jane@example.test";
        Assert.True(AppValidation.IsProfileComplete(user));
    }
}
