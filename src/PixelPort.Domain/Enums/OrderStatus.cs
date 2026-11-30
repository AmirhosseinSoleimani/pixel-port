using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace PixelPort.Domain.Enums;

public enum OrderStatus
{
    PendingPayment = 1,
    Processing = 2,
    Completed = 3,
    Cancelled = 4
}
