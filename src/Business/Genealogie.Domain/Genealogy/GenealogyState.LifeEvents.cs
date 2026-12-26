using System.Globalization;
using Genealogie.Domain.Results;
using static Genealogie.Domain.Genealogy.GenealogyVocabulary;

namespace Genealogie.Domain.Genealogy;

/// <summary>The life events, their places and participants, and the rules that hold for them.</summary>
public sealed partial class GenealogyState
{
    public Dictionary<Guid, LifeEvent> LifeEvents { get; } = [];
    public Dictionary<(Guid Person, string Kind), Guid> PreferredLifeEvents { get; } = [];
    public Dictionary<Guid, string> RuledOutLifeEvents { get; } = [];
    public Dictionary<Guid, Place> Places { get; } = [];
    public Dictionary<Guid, Participant> Participants { get; } = [];

    /// <summary>Everyone a life event is about. The end of a union is about the partners of that union.</summary>
    public IReadOnlyList<Guid> PeopleOf(LifeEvent lifeEvent) =>
        lifeEvent.Details.UnionId is { } id && LifeEvents.TryGetValue(id, out var union)
            ? PeopleOf(union)
            : [lifeEvent.Details.PersonId, .. lifeEvent.Details.Related()];

    /// <summary>Whether a death, or what follows one, is recorded for someone and was not ruled out.</summary>
    public bool IsRecordedAsDead(Guid personId) => LifeEvents.Values.Any(lifeEvent =>
        lifeEvent.Kind is Death or Cremation or Burial or BurialTransfer
        && lifeEvent.Details.PersonId == personId
        && !RuledOutLifeEvents.ContainsKey(lifeEvent.Details.Id));

    /// <summary>Whether someone can be behind an account: one identified person, not recorded as dead.</summary>
    public bool CanHoldAccount(Person person) => person.RecordKind == PersonKind && !IsRecordedAsDead(person.Id);

    /// <summary>The end of a union with the person it is filed under, taken from the union itself.</summary>
    public LifeEvent WithUnionPartner(LifeEvent lifeEvent) =>
        lifeEvent.Details.UnionId is { } id && LifeEvents.TryGetValue(id, out var union)
            ? lifeEvent with { Details = lifeEvent.Details with { PersonId = union.Details.PersonId } }
            : lifeEvent;

    public Result CheckLifeEvent(LifeEvent lifeEvent)
    {
        var details = lifeEvent.Details;
        if (LifeEventKind(lifeEvent.Kind) is not { } kind)
        {
            return GenealogyErrors.InvalidLifeEventKind;
        }

        Func<Result>[] checks =
        [
            () => CheckPeople(kind, lifeEvent),
            () => FitsKind(kind, details) ? Result.Ok() : GenealogyErrors.InvalidFieldsOf(kind),
            () => IsRecordedCertainty(details.Certainty) ? Result.Ok() : UnknownCertainty(),
            () => CheckDate(details.Date),
            () => CheckDate(details.EndDate),
            () => CheckLocation(details.Location),
            () => CheckLocation(details.Origin),
            () => kind.Code == Parentage ? CheckAncestry(details) : Result.Ok(),
        ];
        return checks.Select(check => check()).FirstOrDefault(result => result.IsFailure) ?? Result.Ok();
    }

    private Result CheckPeople(LifeEventKindTerm kind, LifeEvent lifeEvent)
    {
        if (kind.HasUnion && !(lifeEvent.Details.UnionId is { } id && LifeEvents.TryGetValue(id, out var union) && union.Kind == Union))
        {
            return GenealogyErrors.MissingUnion;
        }

        var people = PeopleOf(lifeEvent);
        return !people.All(People.ContainsKey) ? GenealogyErrors.MissingPerson
            : people.Distinct().Count() == people.Count ? Result.Ok()
            : kind.Code == Parentage ? GenealogyErrors.SelfParentage
            : GenealogyErrors.InvalidFieldsOf(kind);
    }

    private static bool FitsKind(LifeEventKindTerm kind, LifeEventDetails details) =>
        details.Related().Count >= kind.MinimumRelated && details.Related().Count <= kind.MaximumRelated
        && (kind.Types is null ? details.Type is null : kind.Types.Allows(details.Type))
        && kind.HasText == !string.IsNullOrWhiteSpace(details.Text)
        && (details.Location is not null || !kind.NeedsLocation)
        && (details.Origin is null || kind.HasOrigin)
        && (details.EndDate is null || kind.HasEndDate)
        && (details.UnionId is null || kind.HasUnion)
        && (details is { PersonUsedSurname: null, PartnerUsedSurname: null } || kind.HasUsedSurnames);

    private Result CheckDate(HistoricalDate? date) =>
        date is null ? Result.Ok()
            : !ValidDate(date.Value, date.Precision) || (date.Value is null && string.IsNullOrWhiteSpace(date.Wording)) ? GenealogyErrors.InvalidDate
            : date.Certainty is not null && !IsRecordedCertainty(date.Certainty) ? UnknownCertainty()
            : Result.Ok();

    private Result CheckLocation(Location? location) =>
        location is null ? Result.Ok()
            : location.PlaceId is { } place && !Places.ContainsKey(place) ? GenealogyErrors.MissingPlace
            : location.PlaceId is null && string.IsNullOrWhiteSpace(location.Wording) ? GenealogyErrors.InvalidLocation
            : location.Certainty is not null && !IsRecordedCertainty(location.Certainty) ? UnknownCertainty()
            : Result.Ok();

    public Result CheckPlace(Place place) =>
        string.IsNullOrWhiteSpace(place.Name) || !PlaceKinds.Allows(place.Kind) ? GenealogyErrors.InvalidPlace
            : !ValidCoordinates(place) ? GenealogyErrors.InvalidCoordinates
            : FindSamePlace(place) is { } same
                ? GenealogyErrors.DuplicateOf(same)
            : Result.Ok();

    /// <summary>Another record of this place, or <c>null</c>.</summary>
    public Place? FindSamePlace(Place place) =>
        Places.Values.FirstOrDefault(other => other.Id != place.Id && AreSamePlace(other, place));

    private static bool ValidCoordinates(Place place) =>
        place is { Latitude: null, Longitude: null, PointPrecision: null }
        || (place is { Latitude: >= -90 and <= 90, Longitude: >= -180 and <= 180 } && PointPrecisions.Allows(place.PointPrecision));

    private static bool AreSamePlace(Place one, Place other) =>
        one.Kind == other.Kind && SameText(one.Name, other.Name) && SameText(one.Within, other.Within);

    // "La Ferté-Macé" and "la ferte mace" name the same place.
    private static bool SameText(string one, string other) =>
        CultureInfo.InvariantCulture.CompareInfo.Compare(one.Trim(), other.Trim(),
            CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace | CompareOptions.IgnoreSymbols) == 0;

    public Result CheckParticipant(Participant participant) =>
        !LifeEvents.ContainsKey(participant.LifeEventId) ? GenealogyErrors.MissingLifeEvent
            : participant.PersonId is { } person && !People.ContainsKey(person) ? GenealogyErrors.MissingPerson
            : (participant.PersonId is null && string.IsNullOrWhiteSpace(participant.Name)) || !ParticipantRoles.Allows(participant.Role)
                ? GenealogyErrors.InvalidParticipant
            : Result.Ok();

    /// <summary>
    /// The candidate to show for a fact that happens once in a life: the one the account holder prefers, otherwise the most certain. Null when
    /// candidates are equally certain, since choosing one would hide the doubt, or when there is none.
    /// </summary>
    public LifeEvent? Retained(Guid personId, string kind)
    {
        var candidates = Candidates(personId).Where(candidate => candidate.Kind == kind).ToArray();
        if (PreferredLifeEvents.TryGetValue((personId, kind), out var preferred)
            && candidates.FirstOrDefault(candidate => candidate.Details.Id == preferred) is { } chosen)
        {
            return chosen;
        }

        var mostCertain = candidates.GroupBy(candidate => Certainties[candidate.Details.Certainty].Order)
            .MinBy(level => level.Key)?.ToArray();
        return mostCertain is [var only] ? only : null;
    }

    private IEnumerable<LifeEvent> Candidates(Guid personId) =>
        LifeEvents.Values.Where(lifeEvent => PeopleOf(lifeEvent).Contains(personId) && !RuledOutLifeEvents.ContainsKey(lifeEvent.Details.Id));

    /// <summary>Advice on dates that cannot follow each other, such as a death before a birth. Tentative records may disagree.</summary>
    public IReadOnlyList<string> ChronologyWarnings(LifeEvent lifeEvent)
    {
        var contradictions = PeopleOf(lifeEvent).SelectMany(Candidates)
            .Where(other => other.Details.Id != lifeEvent.Details.Id)
            .DistinctBy(other => other.Details.Id)
            .Select(other => LifeStage(other) < LifeStage(lifeEvent) ? (Earlier: other, Later: lifeEvent) : (Earlier: lifeEvent, Later: other))
            .Where(pair => LifeStage(pair.Earlier) < LifeStage(pair.Later) && EndsBefore(pair.Later.Details.Date, pair.Earlier.Details.Date))
            .Select(pair => $"The {pair.Later.Kind} ({pair.Later.Details.Date!.Value}) is dated before the {pair.Earlier.Kind} ({pair.Earlier.Details.Date!.Value}).");
        return EndsBefore(lifeEvent.Details.EndDate, lifeEvent.Details.Date) ? [.. contradictions, "The end date is before the date."] : [.. contradictions];
    }

    // Null when the fact has no set moment in a life, as nothing can then be compared with it.
    private static int? LifeStage(LifeEvent lifeEvent) => lifeEvent.Kind switch
    {
        Birth => 0,
        Baptism or Adoption or Union or UnionEnd or Move or Residence or Occupation => 1,
        Death => 2,
        Cremation or Burial => 3,
        BurialTransfer => 4,
        _ => null,
    };

    private static bool EndsBefore(HistoricalDate? one, HistoricalDate? other) => Bounds(one).Latest < Bounds(other).Earliest;

    // An approximate or unknown date bounds nothing: it cannot contradict another one.
    private static (DateOnly Earliest, DateOnly Latest) Bounds(HistoricalDate? date)
    {
        if (date?.Value is null || DatePrecision(date.Precision) is not { } term)
        {
            return (DateOnly.MinValue, DateOnly.MaxValue);
        }

        var start = DateOnly.ParseExact(date.Value, term.Format, CultureInfo.InvariantCulture);
        return date.Precision switch
        {
            "day" => (start, start),
            "month" => (start, start.AddMonths(1).AddDays(-1)),
            "year" => (start, new DateOnly(start.Year, 12, 31)),
            "before_day" or "before_year" => (DateOnly.MinValue, start),
            "after_day" => (start, DateOnly.MaxValue),
            "after_year" => (new DateOnly(start.Year, 12, 31), DateOnly.MaxValue),
            _ => (DateOnly.MinValue, DateOnly.MaxValue),
        };
    }
}
