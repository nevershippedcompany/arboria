using Genealogie.Application.EventSourcing;

namespace Genealogie.Infrastructure.EventStore;

/// <summary>An event as written in the log. Everything but the payload stays in clear so the log can be queried.</summary>
/// <param name="DataSubject">The person whose key protects the payload, when the event holds personal data.</param>
/// <param name="Id">Identifies the event across systems.</param>
/// <param name="Position">The rank of the event in the log, starting at 1.</param>
/// <param name="Type">The stored name of the event type.</param>
/// <param name="Tags">The subjects the event is about.</param>
/// <param name="RecordedAt">When the event was appended, as opposed to when the fact happened.</param>
/// <param name="Payload">The serialized event, protected when it holds personal data.</param>
public sealed record StoredEvent(
    Guid Id,
    long Position,
    string Type,
    IReadOnlyList<Tag> Tags,
    DateTimeOffset RecordedAt,
    Guid? DataSubject,
    string Payload);
