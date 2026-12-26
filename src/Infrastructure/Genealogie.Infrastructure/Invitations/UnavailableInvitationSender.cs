using Genealogie.Application.Invitations;
using Genealogie.Domain.Accounts;

namespace Genealogie.Infrastructure.Invitations;

/// <summary>Stands for the email service where there is none: account holders write to their relatives themselves.</summary>
public sealed class UnavailableInvitationSender : IInvitationSender
{
    public bool IsAvailable => false;

    public Task Send(EmailAddress recipient, AccountName inviterName, Uri invitationPage, CancellationToken cancellationToken) =>
        throw new InvalidOperationException("No email service is configured for invitations.");
}
