using Genealogie.Domain.Accounts;

namespace Genealogie.Application.Invitations.InviteRelative;

public sealed record InviteRelativeCommand(AccountId Actor, Guid PersonId, EmailAddress Email);
