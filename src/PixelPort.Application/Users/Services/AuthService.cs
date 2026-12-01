using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using PixelPort.Application.Abstractions.Persistence;
using PixelPort.Application.Common.Errors;
using PixelPort.Application.Common.Validation;
using PixelPort.Application.Users.Contracts;
using PixelPort.Domain.Users;

namespace PixelPort.Application.Users.Services;

public sealed class AuthService(IStoreDb db)
{
    private const string DemoOtp = "00000";
    private static readonly Regex PhonePattern = new(@"^\+?[0-9]{8,15}$", RegexOptions.Compiled);

    public async Task<OtpStartResponse> StartAsync(OtpStartRequest request, CancellationToken ct)
    {
        var phone = request.PhoneNumber.Trim();
        AppValidation.Must(PhonePattern.IsMatch(phone), "Enter a valid phone number.");
        var now = DateTimeOffset.UtcNow;
        AppValidation.Must(await db.OtpSessions.CountAsync(x => x.PhoneNumber == phone && x.CreatedAt > now.AddMinutes(-10), ct) < 5,
            "Too many OTP requests.", 429);
        var otp = new OtpSession { PhoneNumber = phone, CodeHash = Hash(DemoOtp), ExpiresAt = now.AddMinutes(5) };
        db.OtpSessions.Add(otp);
        await db.SaveChangesAsync(ct);
        return new(otp.Id, otp.ExpiresAt);
    }

    public async Task<LoginResponse> VerifyAsync(OtpVerifyRequest request, CancellationToken ct)
    {
        var otp = await db.OtpSessions.SingleOrDefaultAsync(x => x.Id == request.OtpSessionId, ct);
        AppValidation.Must(otp is not null, "OTP session not found.", 404);
        var now = DateTimeOffset.UtcNow;
        AppValidation.Must(!otp!.IsUsed && otp.ExpiresAt > now, "OTP expired or already used.");
        AppValidation.Must(otp.FailedAttempts < 5, "Too many attempts.", 429);
        if (!string.Equals(otp.CodeHash, Hash(request.Code ?? ""), StringComparison.Ordinal))
        {
            await db.OtpSessions.Where(x => x.Id == otp.Id && !x.IsUsed)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.FailedAttempts, x => x.FailedAttempts + 1), ct);
            throw new AppException(400, "Invalid verification code.");
        }
        var consumed = await db.OtpSessions.Where(x => x.Id == otp.Id && !x.IsUsed && x.ExpiresAt > now && x.FailedAttempts < 5)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.IsUsed, true), ct);
        AppValidation.Must(consumed == 1, "OTP already used.", 409);

        var user = await db.Users.Include(x => x.UserRoles).ThenInclude(x => x.Role)
            .SingleOrDefaultAsync(x => x.PhoneNumber == otp.PhoneNumber, ct);
        if (user is null) { user = new User { PhoneNumber = otp.PhoneNumber }; db.Users.Add(user); }
        var session = new UserSession { UserId = user.Id, ExpiresAt = now.AddDays(30) };
        db.UserSessions.Add(session);
        user.SessionId = session.Id;
        user.ActiveSession = session.Id;
        user.UpdatedAt = now;
        await db.SaveChangesAsync(ct);
        return new(session.Id, UserMapping.ToDto(user));
    }

    public async Task<User> RequireAsync(Guid? sessionId, bool admin, CancellationToken ct)
    {
        AppValidation.Must(sessionId.HasValue && sessionId.Value != Guid.Empty, "Authentication required.", 401);
        var session = await db.UserSessions.Include(x => x.User).ThenInclude(x => x.UserRoles).ThenInclude(x => x.Role)
            .SingleOrDefaultAsync(x => x.Id == sessionId && x.RevokeAt == null && x.ExpiresAt > DateTimeOffset.UtcNow, ct);
        AppValidation.Must(session is not null, "Session invalid or expired.", 401);
        if (admin)
            AppValidation.Must(session!.User.UserRoles.Any(x => x.Role.IsActive && x.Role.Code == "admin"), "Administrator access required.", 403);
        return session!.User;
    }

    public async Task LogoutAsync(User user, CancellationToken ct)
    {
        if (user.SessionId.HasValue)
            await db.UserSessions.Where(x => x.Id == user.SessionId && x.UserId == user.Id && x.RevokeAt == null)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.RevokeAt, DateTimeOffset.UtcNow), ct);
        user.SessionId = null;
        user.ActiveSession = null;
        user.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(ct);
    }

    public async Task<UserDto> UpdateProfileAsync(User user, UpdateProfileRequest request, CancellationToken ct)
    {
        AppValidation.Must((request.FirstName?.Length ?? 0) <= 100 && (request.LastName?.Length ?? 0) <= 100, "Name is too long.");
        AppValidation.Must((request.Email?.Length ?? 0) <= 254, "Email is too long.");
        AppValidation.Must(request.BirthDate is null || request.BirthDate <= DateOnly.FromDateTime(DateTime.UtcNow), "Birth date cannot be in the future.");
        user.FirstName = request.FirstName?.Trim();
        user.LastName = request.LastName?.Trim();
        user.Email = request.Email?.Trim();
        user.BirthDate = request.BirthDate;
        user.Gender = request.Gender?.Trim();
        user.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(ct);
        return UserMapping.ToDto(user);
    }

    private static string Hash(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
}

public static class UserMapping
{
    public static UserDto ToDto(User user) => new(user.Id, user.PhoneNumber, user.FirstName, user.LastName,
        user.Email, user.BirthDate, user.Gender, user.UserRoles.Where(x => x.Role.IsActive).Select(x => x.Role.Code).ToArray(),
        !string.IsNullOrWhiteSpace(user.FirstName) && !string.IsNullOrWhiteSpace(user.LastName) && !string.IsNullOrWhiteSpace(user.Email));
}