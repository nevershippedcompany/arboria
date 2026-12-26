using Genealogie.Domain.Accounts;
using Genealogie.Domain.Invitations;

namespace Genealogie.Application.Invitations.EmailInvitation;

public sealed record EmailInvitationCommand(AccountId Actor, InvitationId InvitationId, Uri InvitationPage);
