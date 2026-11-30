using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace PixelPort.Domain.Enums;

[Flags]
public enum ProductHomeSection
{
    None = 0,
    Popular = 1,
    NewRelease = 2,
    Featured = 4,
    Recommended = 8
}
