using Genealogie.Application.Accounts;
using Genealogie.Application.Common;
using Genealogie.Application.EventSourcing;
using Genealogie.Domain.Invitations;
using Genealogie.Domain.Results;

namespace Genealogie.Application.Invitations.EmailInvitation;

/// <summary>An account holder has an invitation emailed to their relative, for the first time or again.</summary>
public sealed class EmailInvitation(
    IEventStore eventStore,
    IInvitationSender sender,
    IEmailAddressFingerprinter fingerprinter,
    IClock clock)
{
    public async Task<Result> Execute(EmailInvitationCommand command, CancellationToken cancellationToken)
    {
        if (!sender.IsAvailable)
        {
            return InvitationErrors.EmailUnavailable;
        }

        var invitations = await eventStore.Read(InvitationProjection.HistoryOf(command.InvitationId), cancellationToken);
        return await InvitationProjection.Find(invitations)
            .Bind(invitation => invitation.Inviter == command.Actor ? Result.Ok(invitation) : InvitationErrors.NotFound)
            .Bind(invitation => invitation.AcceptedBy is null ? Result.Ok(invitation) : InvitationErrors.AlreadyAccepted)
            .Bind(invitation => eventStore.FindAccount(command.Actor, cancellationToken)
                // Counted before it is sent, so that requests made together cannot exceed the limit.
                .Bind(inviter => Count(invitation, cancellationToken).Map(() => inviter))
                .Then(inviter => sender.Send(invitation.Email, inviter.Name, command.InvitationPage, cancellationToken)))
            .ToResult();
    }

    private async Task<Result> Count(Invitation invitation, CancellationToken cancellationToken)
    {
        var boundary = InvitationProjection.EmailsRequestedBy(invitation.Inviter);
        var history = await eventStore.Read(boundary, cancellationToken);

        return await InvitationEmailLimit.Ensure(history.Events, clock.Now)
            .Map(() => new InvitationEmailRequested(invitation.Id, invitation.Inviter, clock.Now))
            .Bind(requested => eventStore.Append(
                [new TaggedEvent(requested, InvitationProjection.TagsOf(invitation.Id, invitation.Inviter, fingerprinter.Fingerprint(invitation.Email)))],
                new AppendCondition(boundary, history.LastPosition),
                cancellationToken));
    }
}
