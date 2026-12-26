using Genealogie.Domain;

namespace Genealogie.Application.EventSourcing;

/// <summary>
/// Selects the events of one of the given types that carry all the given tags. Used both to read the events a
/// decision depends on and, as a consistency boundary, to detect a conflicting append.
/// </summary>
public sealed record EventQuery(IReadOnlyCollection<Type> EventTypes, IReadOnlyCollection<Tag> Tags)
{
    public static EventQuery For<TEvent>(params Tag[] tags) where TEvent : IDomainEvent => new([typeof(TEvent)], tags);

    public bool Matches(Type eventType, IEnumerable<Tag> eventTags) =>
        EventTypes.Contains(eventType) && Tags.All(eventTags.Contains);
}
