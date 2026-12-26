using Genealogie.Application.EventSourcing;
using Genealogie.Domain.Accounts;
using Genealogie.Domain.Results;

namespace Genealogie.Application.Accounts.GetAccount;

public sealed class GetAccount(IEventStore eventStore)
{
    public Task<Result<Account>> Execute(GetAccountQuery query, CancellationToken cancellationToken) =>
        eventStore.FindAccount(query.AccountId, cancellationToken);
}
