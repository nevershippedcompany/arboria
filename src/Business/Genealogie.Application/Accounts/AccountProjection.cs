using Genealogie.Application.EventSourcing;
using Genealogie.Domain;
using Genealogie.Domain.Accounts;
using Genealogie.Domain.Results;

namespace Genealogie.Application.Accounts;

/// <summary>Rebuilds an account from the events that concern it.</summary>
public static class AccountProjection
{
    public static EventQuery HistoryOf(AccountId id) => EventQuery.For<AccountRegistered>(AccountTags.Account(id));

    public static Maybe<Account> Project(IEnumerable<IDomainEvent> history) =>
        history.OfType<AccountRegistered>().Select(From).FirstOrNone();

    public static Account From(AccountRegistered registered) =>
        new(registered.AccountId, registered.Email, registered.Name);

    public static async Task<Result<Account>> FindAccount(
        this IEventStore eventStore,
        AccountId id,
        CancellationToken cancellationToken) =>
        Project((await eventStore.Read(HistoryOf(id), cancellationToken)).Events).ToResult(AccountErrors.NotFound);
}
