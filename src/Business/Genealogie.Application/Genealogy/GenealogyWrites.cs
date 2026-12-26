using Genealogie.Application.Common;
using Genealogie.Application.EventSourcing;
using Genealogie.Domain.Accounts;
using Genealogie.Domain.Genealogy;
using Genealogie.Domain.Results;

namespace Genealogie.Application.Genealogy;

public sealed record RecordPersonCommand(AccountId Actor, Person Person, bool IsCorrection);
public sealed class RecordPerson(GenealogyJournal journal, IClock clock, IIdentifierGenerator identifiers)
{
    public Task<Result<Guid>> Execute(RecordPersonCommand command, CancellationToken cancellationToken)
    {
        var named = command.Person.WithNameFromParts();
        var person = command.IsCorrection ? named : named with { Id = identifiers.NewIdentifier() };
        return journal.Write<Guid>(command.Actor, GenealogyJournal.People, (state, _) =>
            command.IsCorrection && !state.People.ContainsKey(person.Id)
                ? GenealogyErrors.MissingPerson
                : GenealogyState.CheckPerson(person).Map(() => new GenealogyDecision<Guid>(
                    person.Id, [new PersonRecorded(person, command.Actor, clock.Now)])), cancellationToken);
    }
}

public sealed record RecordSourceCommand(AccountId Actor, Source Source);
public sealed class RecordSource(GenealogyJournal journal, IClock clock, IIdentifierGenerator identifiers)
{
    public Task<Result<Guid>> Execute(RecordSourceCommand command, CancellationToken cancellationToken)
    {
        var source = command.Source with { Id = identifiers.NewIdentifier() };
        return journal.Write<Guid>(command.Actor, EventQuery.For<SourceRecorded>(), (_, _) =>
            GenealogyState.CheckSource(source).Map(() => new GenealogyDecision<Guid>(source.Id,
                [new SourceRecorded(source, command.Actor, clock.Now)])), cancellationToken);
    }
}
