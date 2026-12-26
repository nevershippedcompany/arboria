using Genealogie.Domain.Accounts;
using Genealogie.Domain.Genealogy;

namespace Genealogie.Application.Genealogy;

/// <summary>
/// Every code a genealogy write accepts. The closed lists come from the domain; the certainty levels are those the
/// holder has recorded for their tree, and <see cref="CertaintyNotice"/> says how to create them while there are none.
/// </summary>
public sealed record Vocabulary(
    IReadOnlyList<VocabularyTerm> RecordKinds,
    IReadOnlyList<VocabularyTerm> Privacy,
    IReadOnlyList<LifeEventKindTerm> LifeEventKinds,
    IReadOnlyList<VocabularyTerm> ParticipantRoles,
    IReadOnlyList<VocabularyTerm> PlaceKinds,
    IReadOnlyList<VocabularyTerm> PointPrecisions,
    IReadOnlyList<VocabularyTerm> EvidenceAspects,
    IReadOnlyList<VocabularyTerm> EvidenceRoles,
    IReadOnlyList<VocabularyTerm> SourceAccessLevels,
    IReadOnlyList<VocabularyTerm> DocumentaryReferenceKinds,
    IReadOnlyList<VocabularyTerm> ResearchNoteStatuses,
    IReadOnlyList<DatePrecisionTerm> DatePrecisions,
    IReadOnlyList<VocabularyTerm> RecommendedSourceKinds,
    IReadOnlyList<Certainty> Certainties,
    string? CertaintyNotice);

public sealed class ReadVocabulary(GenealogyJournal journal)
{
    public async Task<Vocabulary> Execute(AccountId owner, CancellationToken cancellationToken)
    {
        var (state, _) = await journal.Read(owner, cancellationToken);
        Certainty[] certainties = [.. state.OrderedCertainties];
        return new Vocabulary(
            GenealogyVocabulary.RecordKinds,
            GenealogyVocabulary.Privacy,
            GenealogyVocabulary.LifeEventKinds,
            GenealogyVocabulary.ParticipantRoles,
            GenealogyVocabulary.PlaceKinds,
            GenealogyVocabulary.PointPrecisions,
            GenealogyVocabulary.EvidenceAspects,
            GenealogyVocabulary.EvidenceRoles,
            GenealogyVocabulary.SourceAccessLevels,
            GenealogyVocabulary.DocumentaryReferenceKinds,
            GenealogyVocabulary.ResearchNoteStatuses,
            GenealogyVocabulary.DatePrecisions,
            GenealogyVocabulary.RecommendedSourceKinds,
            certainties,
            certainties.Length == 0 ? GenealogyVocabulary.NoCertaintyRecorded : null);
    }
}
