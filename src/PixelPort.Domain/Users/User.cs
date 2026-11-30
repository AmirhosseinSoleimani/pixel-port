using PixelPort.Domain.Carts;
using PixelPort.Domain.Orders;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace PixelPort.Domain.Users;

public sealed class User
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string? FirstName { get; set; }
    public string? LastName { get; set; }
    public Guid? ActiveSession { get; set; }
    public required string PhoneNumber { get; set; }
    public string? Email { get; set; }
    public DateOnly? BirthDate { get; set; }
    public string? Gender { get; set; }
    public Guid? SessionId { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
    public Cart? Cart { get; set; }
    public List<UserRole> UserRoles { get; set; } = [];
    public List<UserSession> UserSessions { get; set; } = [];
    public List<Order> Orders { get; set; } = [];
}
