using PixelPort.Domain.Users;
using PixelPort.Application.Common.Errors;

namespace PixelPort.Application.Common.Validation;

public static class AppValidation
{
    public static void Must(bool condition, string message, int statusCode = 400)
    {
        if (!condition) throw new AppException(statusCode, message);
    }

    public static int Page(int value) => Math.Max(1, value);
    public static int PageSize(int value, int maximum = 50) => Math.Clamp(value, 1, maximum);

    public static bool IsProfileComplete(User user) =>
        !string.IsNullOrWhiteSpace(user.FirstName) &&
        !string.IsNullOrWhiteSpace(user.LastName) &&
        !string.IsNullOrWhiteSpace(user.Email);
}
