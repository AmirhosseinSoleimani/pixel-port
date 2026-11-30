using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace PixelPort.Domain.Users;

public sealed class OtpSession
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public required string PhoneNumber { get; set; }
    public required string CodeHash { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset ExpiresAt { get; set; }
    public bool IsUsed { get; set; }
    public int FailedAttempts { get; set; }
}
