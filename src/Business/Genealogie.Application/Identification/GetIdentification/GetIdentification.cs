using Genealogie.Application.EventSourcing;
using Genealogie.Application.Genealogy;
using Genealogie.Domain.Accounts;
using Genealogie.Domain.Genealogy;

namespace Genealogie.Application.Identification.GetIdentification;

public sealed record GetIdentificationQuery(AccountId Actor);

/// <summary>The person of the tree an account holder says they are, or <c>null</c>.</summary>
public sealed class GetIdentification(IEventStore eventStore, GenealogyJournal journal)
{
    public async Task<Person?> Execute(GetIdentificationQuery query, CancellationToken cancellationToken)
    {
        var history = await eventStore.Read(IdentificationProjection.HistoryOf(query.Actor), cancellationToken);
        if (IdentificationProjection.Project(history.Events) is not { } personId)
        {
            return null;
        }

        var (state, _) = await journal.Read(query.Actor, cancellationToken);
        return state.People.GetValueOrDefault(personId);
    }
}
