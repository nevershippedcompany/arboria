using Genealogie.Application.EventSourcing;
using Genealogie.Domain.Results;

namespace Genealogie.Application.Tests.Shared;

public sealed class InMemoryEventStore : IEventStore
{
    private readonly List<(long Position, TaggedEvent Tagged)> log = [];

    public IEnumerable<TaggedEvent> Appended => log.Select(entry => entry.Tagged);

    public Task<EventHistory> Read(EventQuery query, CancellationToken cancellationToken)
    {
        var matching = log.Where(entry => Matches(query, entry.Tagged));
        return Task.FromResult(new EventHistory([.. matching.Select(Sequence)]));
    }

    public Task<Result> Append(IReadOnlyCollection<TaggedEvent> events, AppendCondition condition, CancellationToken cancellationToken)
    {
        if (log.Any(entry => entry.Position > (condition.After ?? 0) && Matches(condition.FailIfEventsMatch, entry.Tagged)))
        {
            return Task.FromResult<Result>(EventStoreErrors.ConcurrentChange);
        }

        Seed([.. events]);
        return Task.FromResult(Result.Ok());
    }

    public void Seed(params TaggedEvent[] events)
    {
        foreach (var tagged in events)
        {
            log.Add((log.Count + 1, tagged));
        }
    }

    private static SequencedEvent Sequence((long Position, TaggedEvent Tagged) entry) =>
        new(Guid.NewGuid(), entry.Position, entry.Tagged.Event, entry.Tagged.Tags, DateTimeOffset.UnixEpoch);

    private static bool Matches(EventQuery query, TaggedEvent tagged) => query.Matches(tagged.Event.GetType(), tagged.Tags);
}
