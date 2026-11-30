using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace PixelPort.Domain.Users;

public sealed class Role
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public required string Title { get; set; }
    public required string Code { get; set; }
    public bool IsActive { get; set; }
    public List<UserRole> UserRoles { get; set; } = [];

}
