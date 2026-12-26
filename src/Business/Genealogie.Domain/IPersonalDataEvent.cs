using Genealogie.Domain.Accounts;

namespace Genealogie.Domain;

/// <summary>An event holding information that identifies or describes a person.</summary>
/// <remarks>
/// Declaring whose data it is lets the event store protect it per person, so that it can later be erased by
/// forgetting that person's key. The business layer never knows how, or whether, the data is protected.
/// </remarks>
public interface IPersonalDataEvent : IDomainEvent
{
    AccountId DataSubject { get; }
}
