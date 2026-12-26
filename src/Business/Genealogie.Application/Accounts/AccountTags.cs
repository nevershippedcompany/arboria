using Genealogie.Application.EventSourcing;
using Genealogie.Domain.Accounts;

namespace Genealogie.Application.Accounts;

public static class AccountTags
{
    public static Tag Account(AccountId id) => new("account", id.ToString());

    public static Tag EmailAddress(string fingerprint) => new("email", fingerprint);
}
