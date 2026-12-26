using Genealogie.Domain;

namespace Genealogie.Application.EventSourcing;

/// <summary>The events matching a query.</summary>
/// <param name="Entries">The matching events with what the log recorded about them, in the order they were appended.</param>
public sealed record EventHistory(IReadOnlyList<SequencedEvent> Entries)
{
    public IReadOnlyList<IDomainEvent> Events => [.. Entries.Select(entry => entry.Event)];

    /// <summary>The position of the last matching event, or <c>null</c> when none matched.</summary>
    public long? LastPosition => Entries.Count == 0 ? null : Entries[^1].Position;
}
