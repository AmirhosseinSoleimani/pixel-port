using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using PixelPort.Domain;

namespace PixelPort.Application;

public sealed class AuthService(IStoreDb db)
{
    private const string DemoOtp = "00000";
    private static readonly Regex PhonePattern = new(@"^\+?[0-9]{8,15}$", RegexOptions.Compiled);

    public async Task<OtpStartResponse> StartAsync(OtpStartRequest input, CancellationToken ct)
    {
        var phone = (input.PhoneNumber ?? "").Trim();
        AppValidation.Must(PhonePattern.IsMatch(phone), "Enter a valid international phone number (8-15 digits).");
        var now = DateTimeOffset.UtcNow;
        var recent = await db.OtpSessions.CountAsync(x => x.PhoneNumber == phone && x.CreatedAt > now.AddMinutes(-10), ct);
        AppValidation.Must(recent < 5, "Too many OTP requests. Try again in 10 minutes.", 429);
        var otp = new OtpSession { PhoneNumber = phone, Code = DemoOtp, ExpiresAt = now.AddMinutes(5) };
        db.OtpSessions.Add(otp);
        await db.SaveChangesAsync(ct);
        return new OtpStartResponse(otp.Id, otp.ExpiresAt);
    }

    public async Task<LoginResponse> VerifyAsync(OtpVerifyRequest input, CancellationToken ct)
    {
        AppValidation.Must(input.OtpSessionId != Guid.Empty && !string.IsNullOrWhiteSpace(input.Code), "OTP session and code are required.");
        var otp = await db.OtpSessions.FirstOrDefaultAsync(x => x.Id == input.OtpSessionId, ct);
        AppValidation.Must(otp is not null, "OTP session not found.", 404);
        var now = DateTimeOffset.UtcNow;
        AppValidation.Must(!otp!.IsUsed && otp.ExpiresAt > now, "OTP has expired or already been used.", 400);
        AppValidation.Must(otp.FailedAttempts < 5, "Too many verification attempts.", 429);
        if (!string.Equals(otp.Code, input.Code, StringComparison.Ordinal))
        {
            await db.OtpSessions.Where(x => x.Id == otp.Id && !x.IsUsed)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.FailedAttempts, x => x.FailedAttempts + 1), ct);
            throw new AppException(400, "Invalid verification code.");
        }
        // Conditional update ensures a demo OTP cannot be consumed by two concurrent requests.
        var consumed = await db.OtpSessions.Where(x => x.Id == otp.Id && !x.IsUsed && x.ExpiresAt > now && x.FailedAttempts < 5)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.IsUsed, true), ct);
        AppValidation.Must(consumed == 1, "OTP was already used.", 409);
        var user = await db.Users.FirstOrDefaultAsync(x => x.PhoneNumber == otp.PhoneNumber, ct);
        if (user is null)
        {
            user = new User { PhoneNumber = otp.PhoneNumber, Role = UserRole.Customer };
            db.Users.Add(user);
        }
        user.SessionId = Guid.NewGuid();
        user.UpdatedAt = now;
        await db.SaveChangesAsync(ct);
        return new LoginResponse(user.SessionId.Value, AppValidation.ToDto(user));
    }

    public async Task<User> RequireAsync(Guid? sessionId, bool admin, CancellationToken ct)
    {
        AppValidation.Must(sessionId is not null && sessionId != Guid.Empty, "Authentication required.", 401);
        var user = await db.Users.FirstOrDefaultAsync(x => x.SessionId == sessionId, ct);
        AppValidation.Must(user is not null, "Session invalid or expired.", 401);
        if (admin) AppValidation.Must(user!.Role == UserRole.Admin, "Administrator access required.", 403);
        return user!;
    }

    public async Task LogoutAsync(User user, CancellationToken ct)
    {
        user.SessionId = null;
        user.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(ct);
    }

    public async Task<UserDto> UpdateAsync(User user, UpdateProfileRequest input, CancellationToken ct)
    {
        AppValidation.Must((input.FirstName?.Length ?? 0) <= 100 && (input.LastName?.Length ?? 0) <= 100,
            "Name is too long.");
        AppValidation.Must((input.Email?.Length ?? 0) <= 254, "Email is too long.");
        if (!string.IsNullOrWhiteSpace(input.Email))
        {
            AppValidation.Must(Regex.IsMatch(input.Email, @"^[^\s@]+@[^\s@]+\.[^\s@]+$"), "Invalid email address.");
        }
        if (input.BirthDate is not null) AppValidation.Must(input.BirthDate <= DateOnly.FromDateTime(DateTime.UtcNow), "Birth date cannot be in the future.");
        if (input.Gender is not null) AppValidation.Must(input.Gender.Length <= 30, "Gender exceeds allowed length.");
        user.FirstName = input.FirstName?.Trim();
        user.LastName = input.LastName?.Trim();
        user.Email = input.Email?.Trim();
        user.Gender = input.Gender?.Trim();
        user.BirthDate = input.BirthDate;
        user.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(ct);
        return AppValidation.ToDto(user);
    }
}
