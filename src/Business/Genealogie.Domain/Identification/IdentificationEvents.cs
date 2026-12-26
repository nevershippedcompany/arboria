using Genealogie.Domain.Accounts;

namespace Genealogie.Domain.Identification;

/// <summary>An account holder said which person of their tree they are. It replaces what they said before.</summary>
/// <remarks>A statement about the account: it proves nothing about the person and grants no access.</remarks>
public sealed record AccountIdentified(Guid PersonId, AccountId InitiatedBy, DateTimeOffset OccurredAt)
    : IUserInitiatedEvent, IPersonalDataEvent
{
    public AccountId DataSubject => InitiatedBy;
}

/// <summary>An account holder took back what they said: they are no one in the tree any more.</summary>
public sealed record AccountIdentificationWithdrawn(AccountId InitiatedBy, DateTimeOffset OccurredAt) : IUserInitiatedEvent;
