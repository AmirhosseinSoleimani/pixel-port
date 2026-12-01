namespace PixelPort.Application.Common.Pricing;

public static class Pricing
{
    public static decimal Calculate(decimal basePrice, decimal discountAmount)
    {
        if (basePrice < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(basePrice), "Base price cannot be negative.");
        }

        if (discountAmount < 0 || discountAmount > basePrice)
        {
            throw new ArgumentOutOfRangeException(nameof(discountAmount), "Discount must be between zero and the base price.");
        }

        return decimal.Round(basePrice - discountAmount, 2, MidpointRounding.AwayFromZero);
    }
}
