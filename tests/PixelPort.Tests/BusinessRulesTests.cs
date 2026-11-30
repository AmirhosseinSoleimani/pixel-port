using PixelPort.Application;
using PixelPort.Domain;
using Xunit;

namespace PixelPort.Tests;

public sealed class BusinessRulesTests
{
    [Theory]
    [InlineData(2_000_000, 25, 1_500_000)]
    [InlineData(1_200_000, 10, 1_080_000)]
    [InlineData(100, 100, 0)]
    [InlineData(50, 0, 50)]
    public void Price_Calculates_OnServer(decimal basePrice, decimal discount, decimal expected) =>
        Assert.Equal(expected, Pricing.Calculate(basePrice, discount));

    [Theory]
    [InlineData(-1, 0)]
    [InlineData(100, -1)]
    [InlineData(100, 101)]
    public void Price_Rejects_Invalid_Values(decimal basePrice, decimal discount) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => Pricing.Calculate(basePrice, discount));

    [Fact]
    public void Price_Rounds_Consistently_Away_From_Zero() =>
        Assert.Equal(1.01m, Pricing.Calculate(1.005m, 0));

    [Fact]
    public void Offer_Validation_Rejects_Negative_Stock_Discount_And_Unknown_Capacity()
    {
        Assert.Throws<AppException>(() => AppValidation.CheckOffer(new(GamePlatform.PS5, 2, 100, 101, 1, true)));
        Assert.Throws<AppException>(() => AppValidation.CheckOffer(new(GamePlatform.PS4, 2, 100, 25, -1, true)));
        Assert.Throws<AppException>(() => AppValidation.CheckOffer(new(GamePlatform.PS4, 11, 100, 25, 1, true)));
        AppValidation.CheckOffer(new(GamePlatform.PS5, 4, 100, 25, 1, true));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(6)]
    public void Rating_Rejects_Values_Outside_1_To_5(int rating) =>
        Assert.Throws<AppException>(() => AppValidation.CheckReview(new(rating, "test")));

    [Fact]
    public void Profile_Requires_First_Last_And_Email()
    {
        var user = new User { PhoneNumber = "+989000000011" };
        Assert.False(AppValidation.ProfileComplete(user));
        user.FirstName = "Jane";
        user.LastName = "Doe";
        user.Email = "jane@example.test";
        Assert.True(AppValidation.ProfileComplete(user));
    }

    [Fact]
    public void HtmlCleaner_Preserves_Allowed_Format_And_Strips_Script_Handlers()
    {
        var cleaned = HtmlCleaner.Clean("<h2 onclick='bad()'>Title</h2><script>alert(1)</script><p>Hello <strong onmouseover='bad()'>World</strong></p><img src='javascript:evil()'>");
        Assert.Contains("<h2>Title</h2>", cleaned);
        Assert.Contains("<strong>World</strong>", cleaned);
        Assert.DoesNotContain("script", cleaned);
        Assert.DoesNotContain("onclick", cleaned);
        Assert.DoesNotContain("javascript:", cleaned);
        Assert.DoesNotContain("alert", cleaned);
    }
}
