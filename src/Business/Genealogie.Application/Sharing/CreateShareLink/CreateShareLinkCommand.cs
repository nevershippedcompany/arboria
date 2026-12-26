using Genealogie.Domain.Accounts;
using Genealogie.Domain.Sharing;

namespace Genealogie.Application.Sharing.CreateShareLink;

public sealed record CreateShareLinkCommand(AccountId Actor, ShareLinkLabel Label);
