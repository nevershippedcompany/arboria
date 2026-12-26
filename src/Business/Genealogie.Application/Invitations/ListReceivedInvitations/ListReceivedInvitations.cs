using Genealogie.Application.Accounts;
using Genealogie.Application.EventSourcing;
using Genealogie.Application.Genealogy;
using Genealogie.Domain.Accounts;
using Genealogie.Domain.Invitations;
using Genealogie.Domain.Results;

namespace Genealogie.Application.Invitations.ListReceivedInvitations;

/// <summary>An invitation as its recipient sees it: who invites them, and as whom.</summary>
public sealed record ReceivedInvitation(Invitation Invitation, AccountName InviterName, string PersonName);

/// <summary>
/// The invitations made to the email address of an account holder, including those made before they had an account.
/// </summary>
public sealed class ListReceivedInvitations(IEventStore eventStore, GenealogyJournal journal, IEmailAddressFingerprinter fingerprinter)
{
    public Task<Result<IReadOnlyList<ReceivedInvitation>>> Execute(AccountId recipient, CancellationToken cancellationToken) =>
        eventStore.FindAccount(recipient, cancellationToken).Bind(async account =>
        {
            var history = await eventStore.Read(InvitationProjection.SentTo(fingerprinter.Fingerprint(account.Email)), cancellationToken);
            var received = Result.Ok<IReadOnlyList<ReceivedInvitation>>([]);
            foreach (var invitation in InvitationProjection.Project(history.Events))
            {
                received = await received.Bind(previous => Describe(invitation, cancellationToken)
                    .Map(next => (IReadOnlyList<ReceivedInvitation>)[.. previous, next]));
            }
            return received;
        });

    private Task<Result<ReceivedInvitation>> Describe(Invitation invitation, CancellationToken cancellationToken) =>
        eventStore.FindAccount(invitation.Inviter, cancellationToken).Map(async inviter =>
        {
            var (state, _) = await journal.Read(invitation.Inviter, cancellationToken);
            return new ReceivedInvitation(invitation, inviter.Name, InvitationProjection.NameOf(state, invitation));
        });
}
