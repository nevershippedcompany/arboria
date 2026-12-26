using Genealogie.Domain.Accounts;
using Genealogie.Domain.Genealogy;

namespace Genealogie.Application.Genealogy;

public sealed record SourceLink(Guid SourceId, string Label, string Url);
public sealed record PersonSource(Guid PersonId, Guid SourceId, string Note);
public sealed record ResearchNote(Guid? PersonId, Guid? SourceId, string Category, string Content, string Status);

/// <summary>
/// A life event and where it stands. For a fact that happens once in a life, several candidates and none retained
/// means the doubt is still open; the other kinds are never retained.
/// </summary>
public sealed record LifeEventView(Guid Id, string Kind, Guid PersonId, HistoricalDate? Date, Location? Location,
    string Certainty, string Note, bool IsRetained, bool IsRuledOut, string RuledOutReason,
    IReadOnlyList<Guid> RelatedIds, string? Type, string? Text, HistoricalDate? EndDate, Location? Origin, Guid? UnionId,
    string? PersonUsedSurname, string? PartnerUsedSurname);

public sealed record Tree(
    IReadOnlyList<Person> People, IReadOnlyList<Source> Sources,
    IReadOnlyList<Evidence> Evidence, IReadOnlyList<Certainty> Certainties, IReadOnlyList<Document> Documents,
    IReadOnlyList<SourceLink> Links, IReadOnlyList<PersonSource> PersonSources, IReadOnlyList<ResearchNote> Notes,
    IReadOnlyList<LifeEventView> LifeEvents, IReadOnlyList<Place> Places, IReadOnlyList<Participant> Participants)
{
    /// <summary>The surnames someone used through their unions, those ruled out left aside.</summary>
    public IReadOnlyList<string> UsedSurnamesOf(Guid personId) =>
        [.. LifeEvents.Where(lifeEvent => !lifeEvent.IsRuledOut)
            .Select(lifeEvent => lifeEvent.PersonId == personId ? lifeEvent.PersonUsedSurname
                : lifeEvent.RelatedIds.Contains(personId) ? lifeEvent.PartnerUsedSurname
                : null)
            .OfType<string>().Distinct()];
}

public sealed record ReadTreeQuery(AccountId Owner);

/// <summary>The whole tree of an account. Who may ask for it is decided before: its owner, or whoever holds a link to it.</summary>
public sealed class ReadTree(GenealogyJournal journal)
{
    public async Task<Tree> Execute(ReadTreeQuery query, CancellationToken cancellationToken)
    {
        var (state, _) = await journal.Read(query.Owner, cancellationToken);
        return Project(state);
    }

    internal static Tree Project(GenealogyState state)
    {
        var references = state.References.Values.ToLookup(record => record.Kind);

        return new Tree(
            [.. state.People.Values],
            [.. state.Sources.Values],
            // A life event withdrawn takes its evidence and participants with it.
            [.. state.Evidence.Values.Where(evidence => state.LifeEvents.ContainsKey(evidence.FactId))],
            [.. state.OrderedCertainties],
            [.. state.Documents.Values],
            [.. references[StoredReferenceKinds.SourceLink]
                .Select(record => new SourceLink(record.SourceId!.Value, record.Fields["label"]!, record.Fields["url"]!))],
            [.. references[StoredReferenceKinds.PersonSource]
                .Select(record => new PersonSource(record.PersonId!.Value, record.SourceId!.Value, record.Fields["note"]!))],
            [.. references[StoredReferenceKinds.ResearchNote]
                .Select(record => new ResearchNote(record.PersonId, record.SourceId, record.Fields["category"]!,
                    record.Fields["content"]!, record.Fields["status"]!))],
            [.. state.LifeEvents.Values.Select(lifeEvent => View(state, lifeEvent))],
            [.. state.Places.Values],
            [.. state.Participants.Values.Where(participant => state.LifeEvents.ContainsKey(participant.LifeEventId))]);
    }

    private static LifeEventView View(GenealogyState state, LifeEvent lifeEvent)
    {
        var (kind, details) = lifeEvent;
        var isRuledOut = state.RuledOutLifeEvents.TryGetValue(details.Id, out var reason);
        var people = state.PeopleOf(lifeEvent);
        var isRetained = GenealogyVocabulary.LifeEventKind(kind)!.IsUnique && state.Retained(details.PersonId, kind)?.Details.Id == details.Id;
        return new LifeEventView(details.Id, kind, people[0], details.Date, details.Location, details.Certainty,
            details.Note, isRetained, isRuledOut, reason ?? "", [.. people.Skip(1)], details.Type, details.Text, details.EndDate,
            details.Origin, details.UnionId, details.PersonUsedSurname, details.PartnerUsedSurname);
    }
}
