using Genealogie.Application.Accounts;
using Genealogie.Application.Common;
using Genealogie.Application.EventSourcing;
using Genealogie.Domain.Invitations;
using Genealogie.Domain.Results;

namespace Genealogie.Application.Invitations.WithdrawInvitation;

/// <summary>An account holder takes back one of their invitations: the relative can no longer read the tree.</summary>
public sealed class WithdrawInvitation(IEventStore eventStore, IEmailAddressFingerprinter fingerprinter, IClock clock)
{
    public async Task<Result> Execute(WithdrawInvitationCommand command, CancellationToken cancellationToken)
    {
        var boundary = InvitationProjection.HistoryOf(command.InvitationId);
        var history = await eventStore.Read(boundary, cancellationToken);

        return await InvitationProjection.Find(history)
            .Bind(invitation => invitation.Inviter == command.Actor ? Result.Ok(invitation) : InvitationErrors.NotFound)
            .Bind(invitation => eventStore.Append(
                [new TaggedEvent(
                    new InvitationWithdrawn(invitation.Id, command.Actor, clock.Now),
                    InvitationProjection.TagsOf(invitation.Id, invitation.Inviter, fingerprinter.Fingerprint(invitation.Email)))],
                new AppendCondition(boundary, history.LastPosition),
                cancellationToken));
    }
}
