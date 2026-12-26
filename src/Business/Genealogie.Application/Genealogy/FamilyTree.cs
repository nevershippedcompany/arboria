using Genealogie.Domain.Genealogy;

namespace Genealogie.Application.Genealogy;

/// <summary>
/// What a relative sees of a tree: the records of their family and the facts about them. Everything that could name
/// someone else is left out: free texts, research notes, sources and their documents.
/// </summary>
internal static class FamilyTree
{
    /// <summary>The facts that remain true of someone when the others who shared them are not named.</summary>
    private static readonly string[] KindsOfHouseholds = [GenealogyVocabulary.Move, GenealogyVocabulary.Residence];

    public static Tree Of(GenealogyState state, Guid personId)
    {
        var family = new Kinship(state).FamilyOf(personId);
        var tree = ReadTree.Project(state);
        LifeEventView[] lifeEvents = [.. tree.LifeEvents.Where(fact => IsVisible(fact, family)).Select(fact => Restrict(fact, family))];
        var factIds = lifeEvents.Select(fact => fact.Id).ToHashSet();
        var placeIds = lifeEvents.SelectMany(fact => new[] { fact.Location?.PlaceId, fact.Origin?.PlaceId }).ToHashSet();

        return new Tree(
            People: [.. tree.People.Where(person => family.Contains(person.Id)).Select(person => person with { Note = "" })],
            Sources: [], Evidence: [],
            Certainties: tree.Certainties,
            Documents: [], Links: [], PersonSources: [], Notes: [],
            LifeEvents: lifeEvents,
            Places: [.. tree.Places.Where(place => placeIds.Contains(place.Id)).Select(place => place with { Note = "" })],
            Participants: [.. tree.Participants
                .Where(participant => factIds.Contains(participant.LifeEventId) && participant.PersonId is { } id && family.Contains(id))
                .Select(participant => participant with { Note = "" })]);
    }

    private static bool IsVisible(LifeEventView fact, IReadOnlySet<Guid> family) =>
        !fact.IsRuledOut && family.Contains(fact.PersonId)
        && (fact.RelatedIds.All(family.Contains) || KindsOfHouseholds.Contains(fact.Kind));

    private static LifeEventView Restrict(LifeEventView fact, IReadOnlySet<Guid> family) =>
        fact with { Note = "", RelatedIds = [.. fact.RelatedIds.Where(family.Contains)] };
}
