using Genealogie.Application.Accounts;
using Genealogie.Application.Common;
using Genealogie.Application.EventSourcing;
using Genealogie.Application.Genealogy;
using Genealogie.Domain.Genealogy;
using Genealogie.Domain.Identification;
using Genealogie.Domain.Results;

namespace Genealogie.Application.Identification.IdentifyAccount;

/// <summary>An account holder says which person of their tree they are.</summary>
public sealed class IdentifyAccount(IEventStore eventStore, GenealogyJournal journal, IClock clock)
{
    public async Task<Result> Execute(IdentifyAccountCommand command, CancellationToken cancellationToken)
    {
        var (state, _) = await journal.Read(command.Actor, cancellationToken);
        var boundary = IdentificationProjection.HistoryOf(command.Actor);
        var history = await eventStore.Read(boundary, cancellationToken);

        return await FindCandidate(state, command).Bind(person =>
            IdentificationProjection.Project(history.Events) == person.Id
                ? Task.FromResult(Result.Ok())
                : eventStore.Append(
                    [new TaggedEvent(new AccountIdentified(person.Id, command.Actor, clock.Now), [AccountTags.Account(command.Actor)])],
                    new AppendCondition(boundary, history.LastPosition),
                    cancellationToken));
    }

    private static Result<Person> FindCandidate(GenealogyState state, IdentifyAccountCommand command) =>
        !state.People.TryGetValue(command.PersonId, out var person)
            ? IdentificationErrors.PersonNotFound
            : state.CanHoldAccount(person)
                ? person
                : IdentificationErrors.NotALivingPerson;
}
