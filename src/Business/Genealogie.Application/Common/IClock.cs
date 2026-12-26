namespace Genealogie.Application.Common;

public interface IClock
{
    DateTimeOffset Now { get; }
}
