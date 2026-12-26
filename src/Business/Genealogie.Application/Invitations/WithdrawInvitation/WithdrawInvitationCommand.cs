using Genealogie.Domain.Accounts;
using Genealogie.Domain.Invitations;

namespace Genealogie.Application.Invitations.WithdrawInvitation;

public sealed record WithdrawInvitationCommand(AccountId Actor, InvitationId InvitationId);
