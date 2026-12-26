using Genealogie.Domain.Accounts;

namespace Genealogie.Application.Identification.IdentifyAccount;

public sealed record IdentifyAccountCommand(AccountId Actor, Guid PersonId);
