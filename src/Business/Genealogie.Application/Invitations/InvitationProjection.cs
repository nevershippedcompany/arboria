using Genealogie.Application.Accounts;
using Genealogie.Application.EventSourcing;
using Genealogie.Domain;
using Genealogie.Domain.Accounts;
using Genealogie.Domain.Genealogy;
using Genealogie.Domain.Invitations;
using Genealogie.Domain.Results;

namespace Genealogie.Application.Invitations;

/// <summary>Rebuilds the invitations in use from the events that concern them.</summary>
public static class InvitationProjection
{
    public static EventQuery HistoryOf(InvitationId id) => About(TagOf(id));

    /// <summary>The invitations an account holder made.</summary>
    public static EventQuery SentBy(AccountId inviter) => About(AccountTags.Account(inviter));

    /// <summary>The invitations made to an email address, whether or not it has an account.</summary>
    public static EventQuery SentTo(string addressFingerprint) => About(AccountTags.EmailAddress(addressFingerprint));

    /// <summary>The emails an account holder asked for, whatever became of the invitations.</summary>
    public static EventQuery EmailsRequestedBy(AccountId inviter) => EventQuery.For<InvitationEmailRequested>(AccountTags.Account(inviter));

    /// <summary>What every event of an invitation carries, so that each query above finds its whole history.</summary>
    public static IReadOnlyCollection<Tag> TagsOf(InvitationId id, AccountId inviter, string addressFingerprint) =>
        [TagOf(id), AccountTags.Account(inviter), AccountTags.EmailAddress(addressFingerprint)];

    public static IReadOnlyList<Invitation> Project(IReadOnlyList<IDomainEvent> history)
    {
        var withdrawn = history.OfType<InvitationWithdrawn>().Select(withdrawal => withdrawal.InvitationId).ToHashSet();
        var acceptedBy = history.OfType<InvitationAccepted>().ToDictionary(accepted => accepted.InvitationId, accepted => accepted.InitiatedBy);
        return [.. history.OfType<RelativeInvited>()
            .Where(invited => !withdrawn.Contains(invited.InvitationId))
            .Select(invited => From(invited, acceptedBy.GetValueOrDefault(invited.InvitationId)))];
    }

    public static Result<Invitation> Find(EventHistory history) =>
        Project(history.Events).FirstOrNone().ToResult(InvitationErrors.NotFound);

    public static Invitation From(RelativeInvited invited, AccountId? acceptedBy = null) =>
        new(invited.InvitationId, invited.InitiatedBy, invited.PersonId, invited.Email, invited.OccurredAt, acceptedBy);

    /// <remarks>
    /// Empty when the person left the tree at the very moment they were invited: the invitation must still be listed, to be withdrawn.
    /// </remarks>
    public static string NameOf(GenealogyState state, Invitation invitation) =>
        state.People.GetValueOrDefault(invitation.PersonId)?.Name ?? "";

    private static Tag TagOf(InvitationId id) => new("invitation", id.ToString());

    private static EventQuery About(Tag tag) =>
        new([typeof(RelativeInvited), typeof(InvitationAccepted), typeof(InvitationWithdrawn)], [tag]);
}
