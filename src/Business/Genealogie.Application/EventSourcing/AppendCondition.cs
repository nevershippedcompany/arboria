namespace Genealogie.Application.EventSourcing;

/// <summary>Makes an append fail if the facts a decision was taken on have changed in the meantime.</summary>
/// <param name="FailIfEventsMatch">The consistency boundary: the events the decision depends on.</param>
/// <param name="After">The last position the decision saw, or <c>null</c> when it saw no event.</param>
public sealed record AppendCondition(EventQuery FailIfEventsMatch, long? After);
