using Genealogie.Domain.Results;
using static Genealogie.Domain.Genealogy.GenealogyVocabulary;

namespace Genealogie.Domain.Genealogy;

/// <summary>How the record of a person leaves the tree: withdrawn once nothing refers to it, or merged into another.</summary>
public sealed partial class GenealogyState
{
    /// <summary>The records absorbed by a merge, with the one that stands for them now.</summary>
    public Dictionary<Guid, Guid> MergedPeople { get; } = [];

    public Result CheckWithdrawal(Guid personId)
    {
        if (!People.ContainsKey(personId))
        {
            return GenealogyErrors.MissingPerson;
        }

        Guid[] lifeEvents = [.. LifeEventsAbout(personId).Select(lifeEvent => lifeEvent.Details.Id)];
        // A life event withdrawn takes its participants with it.
        Guid[] participants = [.. Participants.Values
            .Where(participant => participant.PersonId == personId && LifeEvents.ContainsKey(participant.LifeEventId))
            .Select(participant => participant.Id)];
        var references = References.Values.Count(reference => reference.PersonId == personId);
        return lifeEvents.Length + participants.Length + references == 0
            ? Result.Ok()
            : GenealogyErrors.PersonInUseBy(lifeEvents, participants, references);
    }

    public Result CheckMerge(Guid keptId, Guid absorbedId)
    {
        if (!People.TryGetValue(keptId, out var kept) || !People.TryGetValue(absorbedId, out var absorbed))
        {
            return GenealogyErrors.MissingPerson;
        }

        if (keptId == absorbedId)
        {
            return GenealogyErrors.SamePerson;
        }

        Guid[] shared = [.. LifeEventsAbout(keptId).Intersect(LifeEventsAbout(absorbedId)).Select(lifeEvent => lifeEvent.Details.Id)];
        return kept.RecordKind != absorbed.RecordKind ? GenealogyErrors.DifferentRecordKinds
            : shared.Length > 0 ? GenealogyErrors.LinkedBy(shared)
            : Result.Ok();
    }

    public IEnumerable<LifeEvent> LifeEventsAbout(Guid personId) =>
        LifeEvents.Values.Where(lifeEvent => PeopleOf(lifeEvent).Contains(personId));

    /// <summary>
    /// The parentages of someone that repeat another between the same two people, as a merge can leave, each with the
    /// one to keep: the most certain, then the first recorded.
    /// </summary>
    public IReadOnlyList<(LifeEvent Repeated, LifeEvent Kept)> RepeatedParentagesOf(Guid personId) =>
        [.. ActiveParentagesOf(personId)
            .GroupBy(parentage => (Parent: parentage.Details.PersonId, Child: parentage.Details.Related()[0]))
            .Select(same => same.OrderBy(parentage => Certainties[parentage.Details.Certainty].Order).ToArray())
            .SelectMany(same => same.Skip(1).Select(repeated => (repeated, same[0])))];

    public Result CheckAncestryOf(Guid personId) =>
        ActiveParentagesOf(personId).Select(parentage => CheckAncestry(parentage.Details))
            .FirstOrDefault(result => result.IsFailure) ?? Result.Ok();

    internal void Merge(Guid keptId, Guid absorbedId)
    {
        MovePreferences(keptId, absorbedId);

        Guid Survivor(Guid id) => id == absorbedId ? keptId : id;
        foreach (var (id, lifeEvent) in LifeEvents.ToArray())
        {
            var details = lifeEvent.Details;
            LifeEvents[id] = lifeEvent with
            {
                Details = details with { PersonId = Survivor(details.PersonId), RelatedIds = details.RelatedIds?.Select(Survivor).ToArray() },
            };
        }
        foreach (var (id, participant) in Participants.Where(entry => entry.Value.PersonId == absorbedId).ToArray())
        {
            Participants[id] = participant with { PersonId = keptId };
        }
        foreach (var (id, reference) in References.Where(entry => entry.Value.PersonId == absorbedId).ToArray())
        {
            References[id] = reference with { PersonId = keptId };
        }

        People.Remove(absorbedId);
        foreach (var earlier in MergedPeople.Where(entry => entry.Value == absorbedId).Select(entry => entry.Key).ToArray())
        {
            MergedPeople[earlier] = keptId;
        }
        MergedPeople[absorbedId] = keptId;
    }

    // A choice made among the candidates of the absorbed record says nothing about those the kept one already had.
    private void MovePreferences(Guid keptId, Guid absorbedId)
    {
        var decided = Candidates(keptId).Select(candidate => candidate.Kind).ToHashSet();
        foreach (var ((person, kind), preferred) in PreferredLifeEvents.Where(entry => entry.Key.Person == absorbedId).ToArray())
        {
            PreferredLifeEvents.Remove((person, kind));
            if (!decided.Contains(kind))
            {
                PreferredLifeEvents[(keptId, kind)] = preferred;
            }
        }
    }

    private IEnumerable<LifeEvent> ActiveParentagesOf(Guid personId) => Candidates(personId).Where(candidate => candidate.Kind == Parentage);
}
