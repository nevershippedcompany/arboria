using Genealogie.Domain.Results;

namespace Genealogie.Application.EventSourcing;

/// <summary>The append-only log of every business fact.</summary>
public interface IEventStore
{
    Task<EventHistory> Read(EventQuery query, CancellationToken cancellationToken);

    /// <returns>A failure when the condition is not met: the decision must be taken again on fresh events.</returns>
    Task<Result> Append(IReadOnlyCollection<TaggedEvent> events, AppendCondition condition, CancellationToken cancellationToken);
}
