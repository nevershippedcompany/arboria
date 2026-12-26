using Genealogie.Application.EventSourcing;
using Genealogie.Application.Genealogy;
using Genealogie.Domain.Accounts;
using Genealogie.Domain.Invitations;
using Genealogie.Domain.Results;

namespace Genealogie.Application.Invitations.ReadFamilyTree;

public sealed record ReadFamilyTreeQuery(AccountId Actor, InvitationId InvitationId);

/// <summary>
/// A relative reads the part of a tree about their family, as it is now, through the invitation they accepted.
/// </summary>
public sealed class ReadFamilyTree(IEventStore eventStore, GenealogyJournal journal)
{
    public async Task<Result<Tree>> Execute(ReadFamilyTreeQuery query, CancellationToken cancellationToken) =>
        await InvitationProjection.Find(await eventStore.Read(InvitationProjection.HistoryOf(query.InvitationId), cancellationToken))
            .Bind(invitation => invitation.AcceptedBy == query.Actor ? Result.Ok(invitation) : InvitationErrors.NotFound)
            .Map(async invitation =>
            {
                var (state, _) = await journal.Read(invitation.Inviter, cancellationToken);
                return FamilyTree.Of(state, invitation.PersonId);
            });
}
