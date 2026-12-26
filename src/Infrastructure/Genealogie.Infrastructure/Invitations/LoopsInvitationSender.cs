using Genealogie.Application.Invitations;
using Genealogie.Domain.Accounts;
using Genealogie.Infrastructure.Loops;
using Microsoft.Extensions.Options;

namespace Genealogie.Infrastructure.Invitations;

/// <summary>Emails an invitation with a Loops transactional email, once one is configured.</summary>
public sealed class LoopsInvitationSender(HttpClient http, IOptions<LoopsOptions> options) : IInvitationSender
{
    public bool IsAvailable => options.Value.InvitationTransactionalId.Length > 0;

    public Task Send(EmailAddress recipient, AccountName inviterName, Uri invitationPage, CancellationToken cancellationToken) =>
        http.SendLoopsEmail(options.Value.ApiKey, options.Value.InvitationTransactionalId, recipient,
            new { inviterName = inviterName.Value, invitationUrl = invitationPage.AbsoluteUri }, cancellationToken);
}
