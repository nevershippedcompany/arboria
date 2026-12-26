namespace Genealogie.Domain;

/// <summary>An immutable business fact, named in the past tense.</summary>
public interface IDomainEvent
{
    /// <summary>
    /// When the event was created, always read from the clock. A date the user states about the fact is a separate,
    /// business-named field.
    /// </summary>
    DateTimeOffset OccurredAt { get; }
}
