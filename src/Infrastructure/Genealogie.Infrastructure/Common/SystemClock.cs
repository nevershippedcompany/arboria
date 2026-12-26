using Genealogie.Application.Common;

namespace Genealogie.Infrastructure.Common;

public sealed class SystemClock : IClock
{
    public DateTimeOffset Now => DateTimeOffset.UtcNow;
}
