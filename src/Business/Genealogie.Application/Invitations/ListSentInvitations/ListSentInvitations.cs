using Genealogie.Application.EventSourcing;
using Genealogie.Application.Genealogy;
using Genealogie.Domain.Accounts;
using Genealogie.Domain.Invitations;

namespace Genealogie.Application.Invitations.ListSentInvitations;

/// <summary>An invitation with the name its person has now.</summary>
public sealed record SentInvitation(Invitation Invitation, string PersonName);

/// <summary>The invitations to their tree an account holder has in use, in the order they were made.</summary>
public sealed class ListSentInvitations(IEventStore eventStore, GenealogyJournal journal)
{
    public async Task<IReadOnlyList<SentInvitation>> Execute(AccountId inviter, CancellationToken cancellationToken)
    {
        var history = await eventStore.Read(InvitationProjection.SentBy(inviter), cancellationToken);
        var (state, _) = await journal.Read(inviter, cancellationToken);

        return [.. InvitationProjection.Project(history.Events)
            .Select(invitation => new SentInvitation(invitation, InvitationProjection.NameOf(state, invitation)))];
    }
}
