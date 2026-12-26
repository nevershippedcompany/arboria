using Genealogie.Domain.Accounts;

namespace Genealogie.Domain.Invitations;

/// <summary>
/// An account holder said that whoever owns an email address is a person of their tree, and may read the part of it
/// about their family. Nobody needs to have an account with this address yet.
/// </summary>
public sealed record RelativeInvited(
    InvitationId InvitationId,
    Guid PersonId,
    EmailAddress Email,
    AccountId InitiatedBy,
    DateTimeOffset OccurredAt) : IUserInitiatedEvent, IPersonalDataEvent
{
    // The address may belong to someone who has no account: it is protected under a key of the invitation's own.
    public AccountId DataSubject => new(InvitationId.Value);
}

/// <summary>The inviter asked for an invitation to be emailed. It counts even if the email could not leave.</summary>
public sealed record InvitationEmailRequested(InvitationId InvitationId, AccountId InitiatedBy, DateTimeOffset OccurredAt) : IUserInitiatedEvent;

/// <summary>The owner of the invited address accepted: from now on their account reads the tree.</summary>
public sealed record InvitationAccepted(InvitationId InvitationId, AccountId InitiatedBy, DateTimeOffset OccurredAt) : IUserInitiatedEvent;

/// <summary>The account holder took an invitation back, accepted or not: it opens nothing any more.</summary>
public sealed record InvitationWithdrawn(InvitationId InvitationId, AccountId InitiatedBy, DateTimeOffset OccurredAt) : IUserInitiatedEvent;
