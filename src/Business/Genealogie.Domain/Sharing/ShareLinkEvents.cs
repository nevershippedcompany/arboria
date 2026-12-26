using Genealogie.Domain.Accounts;

namespace Genealogie.Domain.Sharing;

/// <summary>An account holder opened the tree to whoever holds a new link. The secret itself is never recorded.</summary>
public sealed record ShareLinkCreated(
    ShareLinkId LinkId,
    ShareLinkLabel Label,
    string SecretFingerprint,
    AccountId InitiatedBy,
    DateTimeOffset OccurredAt) : IUserInitiatedEvent, IPersonalDataEvent
{
    // The label usually names someone who has no account: it is protected under a key of the link's own.
    public AccountId DataSubject => new(LinkId.Value);
}

/// <summary>An account holder withdrew a link: it opens nothing any more.</summary>
public sealed record ShareLinkRevoked(ShareLinkId LinkId, AccountId InitiatedBy, DateTimeOffset OccurredAt) : IUserInitiatedEvent;
