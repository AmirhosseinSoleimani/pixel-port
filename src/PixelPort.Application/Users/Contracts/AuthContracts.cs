namespace PixelPort.Application.Users.Contracts;

public sealed record OtpStartRequest(string PhoneNumber);

public sealed record OtpVerifyRequest(Guid OtpSessionId, string Code);

public sealed record OtpStartResponse(Guid OtpSessionId, DateTimeOffset ExpiresAt);

public sealed record LoginResponse(Guid SessionId, UserDto User);
