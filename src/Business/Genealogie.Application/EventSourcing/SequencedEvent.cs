using Genealogie.Domain;

namespace Genealogie.Application.EventSourcing;

/// <summary>An event as the log holds it: the business fact wrapped in what the log adds when appending it.</summary>
/// <param name="Id">Identifies the event across systems, so a consumer can ignore one it has already handled.</param>
/// <param name="Position">The rank of the event in the log, starting at 1.</param>
/// <param name="Event">The business fact.</param>
/// <param name="Tags">The subjects the event is about.</param>
/// <param name="RecordedAt">When the event was appended, as opposed to when the fact happened.</param>
public sealed record SequencedEvent(
    Guid Id,
    long Position,
    IDomainEvent Event,
    IReadOnlyCollection<Tag> Tags,
    DateTimeOffset RecordedAt);
