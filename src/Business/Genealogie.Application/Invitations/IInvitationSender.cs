using Genealogie.Domain.Accounts;

namespace Genealogie.Application.Invitations;

/// <summary>Writes to an invited relative on behalf of the account holder who invites them.</summary>
public interface IInvitationSender
{
    /// <summary>Whether this installation can send invitations; otherwise account holders write themselves.</summary>
    bool IsAvailable { get; }

    /// <param name="recipient">The invited address.</param>
    /// <param name="inviterName">Who invites. The person of the tree is never named: the address may be mistyped.</param>
    /// <param name="invitationPage">Where the relative accepts.</param>
    /// <param name="cancellationToken">Cancels the sending.</param>
    Task Send(EmailAddress recipient, AccountName inviterName, Uri invitationPage, CancellationToken cancellationToken);
}
