using Genealogie.Application.Accounts;
using Genealogie.Application.Common;
using Genealogie.Application.EventSourcing;
using Genealogie.Domain.Invitations;
using Genealogie.Domain.Results;

namespace Genealogie.Application.Invitations.AcceptInvitation;

/// <summary>
/// The owner of the invited address accepts. Their account proves they own it, since it was opened with a code sent
/// there. Doing it again changes nothing.
/// </summary>
public sealed class AcceptInvitation(IEventStore eventStore, IEmailAddressFingerprinter fingerprinter, IClock clock)
{
    public async Task<Result> Execute(AcceptInvitationCommand command, CancellationToken cancellationToken)
    {
        var boundary = InvitationProjection.HistoryOf(command.InvitationId);
        var history = await eventStore.Read(boundary, cancellationToken);

        return await eventStore.FindAccount(command.Actor, cancellationToken)
            .Bind(account => InvitationProjection.Find(history)
                .Bind(invitation => invitation.Email == account.Email ? Result.Ok(invitation) : InvitationErrors.NotFound))
            .Bind(invitation => invitation.AcceptedBy is not null
                ? Task.FromResult(Result.Ok())
                : eventStore.Append(
                    [new TaggedEvent(
                        new InvitationAccepted(invitation.Id, command.Actor, clock.Now),
                        InvitationProjection.TagsOf(invitation.Id, invitation.Inviter, fingerprinter.Fingerprint(invitation.Email)))],
                    new AppendCondition(boundary, history.LastPosition),
                    cancellationToken));
    }
}
