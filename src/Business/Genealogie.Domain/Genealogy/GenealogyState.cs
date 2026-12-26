using System.Globalization;
using Genealogie.Domain.Results;
using static Genealogie.Domain.Genealogy.GenealogyVocabulary;

namespace Genealogie.Domain.Genealogy;

public sealed partial class GenealogyState
{
    public Dictionary<Guid, Person> People { get; } = [];
    public Dictionary<Guid, Source> Sources { get; } = [];
    public Dictionary<EvidenceKey, Evidence> Evidence { get; } = [];
    public Dictionary<string, Certainty> Certainties { get; } = [];
    public Dictionary<Guid, DocumentaryRecord> References { get; } = [];
    public Dictionary<Guid, Document> Documents { get; } = [];

    /// <summary>The recorded certainty levels, in their display order.</summary>
    public IEnumerable<Certainty> OrderedCertainties => Certainties.Values.OrderBy(certainty => certainty.Order).ThenBy(certainty => certainty.Code);

    public static Result CheckPerson(Person person) =>
        string.IsNullOrWhiteSpace(person.Name) || !RecordKinds.Allows(person.RecordKind) || !Privacy.Allows(person.Privacy)
            ? GenealogyErrors.InvalidPerson : Result.Ok();

    public static Result CheckSource(Source source) =>
        string.IsNullOrWhiteSpace(source.Title) || string.IsNullOrWhiteSpace(source.Kind) || !SourceAccessLevels.Allows(source.AccessLevel)
            ? GenealogyErrors.InvalidSource : Result.Ok();

    private bool IsRecordedCertainty(string? code) => code is not null && Certainties.ContainsKey(code);

    private Error UnknownCertainty() =>
        GenealogyErrors.UnknownCertaintyAmong(OrderedCertainties.Select(certainty => certainty.Code));

    private static bool ValidDate(string? date, string? precision) =>
        date is null || precision is null
            ? date is null && precision is null
            : DatePrecision(precision) is { } term
                && DateOnly.TryParseExact(date, term.Format, CultureInfo.InvariantCulture, DateTimeStyles.None, out _);

    // Ruled out parentages no longer count: reopening one checks it again.
    private Result CheckAncestry(LifeEventDetails candidate)
    {
        var child = candidate.Related()[0];
        var parents = LifeEvents.Values
            .Where(lifeEvent => lifeEvent.Kind == Parentage && lifeEvent.Details.Id != candidate.Id && !RuledOutLifeEvents.ContainsKey(lifeEvent.Details.Id))
            .ToLookup(lifeEvent => lifeEvent.Details.Related()[0], lifeEvent => lifeEvent.Details.PersonId);
        if (parents[child].Contains(candidate.PersonId))
        {
            return GenealogyErrors.DuplicateParentage;
        }

        var pending = new Stack<Guid>();
        var visited = new HashSet<Guid>();
        pending.Push(candidate.PersonId);
        while (pending.TryPop(out var person))
        {
            if (person == child)
            {
                return GenealogyErrors.AncestryCycle;
            }

            if (visited.Add(person))
            {
                foreach (var parent in parents[person])
                {
                    pending.Push(parent);
                }
            }
        }

        return Result.Ok();
    }

    public Result CheckEvidence(Evidence evidence) =>
        !LifeEvents.ContainsKey(evidence.FactId) ? GenealogyErrors.MissingLifeEvent
            : !Sources.ContainsKey(evidence.SourceId) ? GenealogyErrors.MissingSource
            : !EvidenceRoles.Allows(evidence.Role) || !EvidenceAspects.Allows(evidence.Aspect) ? GenealogyErrors.InvalidEvidence
            : Evidence.ContainsKey(evidence.Key()) ? GenealogyErrors.DuplicateEvidence
            : Result.Ok();
}
