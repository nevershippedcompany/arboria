using Genealogie.Domain.Results;

namespace Genealogie.Application.EventSourcing;

public static class EventStoreErrors
{
    public static readonly Error ConcurrentChange =
        new("event_store.concurrent_change", "Another change happened at the same time. Please try again.");
}
