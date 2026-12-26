using Genealogie.Application.Accounts;
using Genealogie.Application.Common;
using Genealogie.Application.EventSourcing;
using Genealogie.Domain.Accounts;
using Genealogie.Domain.Identification;
using Genealogie.Domain.Results;

namespace Genealogie.Application.Identification.WithdrawIdentification;

public sealed record WithdrawIdentificationCommand(AccountId Actor);

/// <summary>An account holder takes back who they said they are. Doing it again changes nothing.</summary>
public sealed class WithdrawIdentification(IEventStore eventStore, IClock clock)
{
    public async Task<Result> Execute(WithdrawIdentificationCommand command, CancellationToken cancellationToken)
    {
        var boundary = IdentificationProjection.HistoryOf(command.Actor);
        var history = await eventStore.Read(boundary, cancellationToken);

        return IdentificationProjection.Project(history.Events) is null
            ? Result.Ok()
            : await eventStore.Append(
                [new TaggedEvent(new AccountIdentificationWithdrawn(command.Actor, clock.Now), [AccountTags.Account(command.Actor)])],
                new AppendCondition(boundary, history.LastPosition),
                cancellationToken);
    }
}
