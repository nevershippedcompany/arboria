using Genealogie.Application.Common;
using Genealogie.Application.EventSourcing;
using Genealogie.Domain.Accounts;
using Genealogie.Domain.Genealogy;
using Genealogie.Domain.Results;

namespace Genealogie.Application.Genealogy;

public sealed record RecordPlaceCommand(AccountId Actor, Place Place, bool IsCorrection);
public sealed class RecordPlace(GenealogyJournal journal, IClock clock, IIdentifierGenerator identifiers)
{
    public Task<Result<Guid>> Execute(RecordPlaceCommand command, CancellationToken cancellationToken)
    {
        var place = command.IsCorrection ? command.Place : command.Place with { Id = identifiers.NewIdentifier() };
        return journal.Write<Guid>(command.Actor, EventQuery.For<PlaceRecorded>(), (state, _) =>
            command.IsCorrection && !state.Places.ContainsKey(place.Id)
                ? GenealogyErrors.MissingPlace
                : state.CheckPlace(place).Map(() => new GenealogyDecision<Guid>(
                    place.Id, [new PlaceRecorded(place, command.Actor, clock.Now)])), cancellationToken);
    }
}
