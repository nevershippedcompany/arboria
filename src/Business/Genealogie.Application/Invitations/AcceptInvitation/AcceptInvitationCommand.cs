using Genealogie.Domain.Accounts;
using Genealogie.Domain.Invitations;

namespace Genealogie.Application.Invitations.AcceptInvitation;

public sealed record AcceptInvitationCommand(AccountId Actor, InvitationId InvitationId);
