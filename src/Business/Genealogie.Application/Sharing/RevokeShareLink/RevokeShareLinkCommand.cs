using Genealogie.Domain.Accounts;
using Genealogie.Domain.Sharing;

namespace Genealogie.Application.Sharing.RevokeShareLink;

public sealed record RevokeShareLinkCommand(AccountId Actor, ShareLinkId LinkId);
