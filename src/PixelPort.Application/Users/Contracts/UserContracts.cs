namespace PixelPort.Application.Users.Contracts;

public sealed record UserDto(
    Guid Id,
    string PhoneNumber,
    string? FirstName,
    string? LastName,
    string? Email,
    DateOnly? BirthDate,
    string? Gender,
    IReadOnlyList<string> Roles,
    bool IsProfileComplete);

public sealed record UpdateProfileRequest(
    string? FirstName,
    string? LastName,
    string? Email,
    DateOnly? BirthDate,
    string? Gender);

public sealed record AdminUserDto(
    Guid Id,
    string PhoneNumber,
    string? FirstName,
    string? LastName,
    string? Email,
    IReadOnlyList<string> Roles,
    DateTimeOffset CreatedAt);
