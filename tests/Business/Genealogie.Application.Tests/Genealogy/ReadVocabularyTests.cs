using FluentAssertions;
using Genealogie.Application.Genealogy;
using Genealogie.Application.Tests.Shared;
using Genealogie.Domain.Genealogy;

namespace Genealogie.Application.Tests.Genealogy;

public sealed class ReadVocabularyTests
{
    [Fact]
    public async Task A_new_journal_has_no_certainty_level_and_says_how_to_create_one()
    {
        var vocabulary = await new GenealogyApplication(emptyJournal: true).ReadVocabulary.Execute(GenealogyApplication.Owner, CancellationToken.None);

        vocabulary.Certainties.Should().BeEmpty();
        vocabulary.CertaintyNotice.Should().Be(GenealogyVocabulary.NoCertaintyRecorded);
    }

    [Fact]
    public async Task A_new_journal_refuses_any_life_event_until_a_certainty_level_is_recorded()
    {
        var application = new GenealogyApplication(emptyJournal: true);
        var parent = await application.Person("Personne Fictive A");
        var child = await application.Person("Personne Fictive B");

        var refused = (await application.Parentage(parent, child, "HYPOTHESE")).ShouldFail();
        await RecordHypothesis(application);

        refused.Message.Should().Be(GenealogyVocabulary.NoCertaintyRecorded);
        (await application.Parentage(parent, child, "HYPOTHESE")).ShouldSucceed();
    }

    [Fact]
    public async Task The_recorded_certainty_levels_are_listed_in_their_order_with_their_definition()
    {
        var application = new GenealogyApplication(emptyJournal: true);
        await RecordHypothesis(application, order: 2);
        (await application.RecordCertainty.Execute(new RecordCertaintyCommand(
            GenealogyApplication.Owner, "ATTESTE", "Attesté", "Définition fictive.", 1), CancellationToken.None)).ShouldSucceed();

        var vocabulary = await application.ReadVocabulary.Execute(GenealogyApplication.Owner, CancellationToken.None);

        vocabulary.Certainties.Select(certainty => certainty.Code).Should().Equal("ATTESTE", "HYPOTHESE");
        vocabulary.Certainties[1].Definition.Should().Be("Proposition fictive à vérifier.");
        vocabulary.CertaintyNotice.Should().BeNull();
    }

    [Fact]
    public async Task Recording_a_certainty_level_again_changes_its_wording_and_keeps_its_identity()
    {
        var application = new GenealogyApplication(emptyJournal: true);
        var first = await RecordHypothesis(application);

        var second = (await application.RecordCertainty.Execute(new RecordCertaintyCommand(
            GenealogyApplication.Owner, "HYPOTHESE", "Hypothèse", "Nouvelle définition fictive.", 3), CancellationToken.None)).ShouldSucceed();

        second.Should().Be(first);
        (await application.ReadVocabulary.Execute(GenealogyApplication.Owner, CancellationToken.None)).Certainties
            .Should().ContainSingle().Which.Definition.Should().Be("Nouvelle définition fictive.");
    }

    [Fact]
    public async Task A_certainty_level_needs_a_code_a_label_and_a_definition()
    {
        var application = new GenealogyApplication(emptyJournal: true);

        var refused = await application.RecordCertainty.Execute(new RecordCertaintyCommand(
            GenealogyApplication.Owner, "HYPOTHESE", "Hypothèse", " ", 1), CancellationToken.None);

        refused.ShouldFail().Code.Should().Be("genealogy.certainty_fields");
    }

    [Fact]
    public async Task The_closed_lists_are_those_the_domain_validates()
    {
        var vocabulary = await new GenealogyApplication().ReadVocabulary.Execute(GenealogyApplication.Owner, CancellationToken.None);

        vocabulary.RecordKinds.Should().Equal(GenealogyVocabulary.RecordKinds);
        vocabulary.Privacy.Should().Equal(GenealogyVocabulary.Privacy);
        vocabulary.LifeEventKinds.Should().Equal(GenealogyVocabulary.LifeEventKinds);
        vocabulary.EvidenceRoles.Should().Equal(GenealogyVocabulary.EvidenceRoles);
        vocabulary.SourceAccessLevels.Should().Equal(GenealogyVocabulary.SourceAccessLevels);
        vocabulary.DocumentaryReferenceKinds.Should().Equal(GenealogyVocabulary.DocumentaryReferenceKinds);
        vocabulary.ResearchNoteStatuses.Should().Equal(GenealogyVocabulary.ResearchNoteStatuses);
        vocabulary.DatePrecisions.Should().Equal(GenealogyVocabulary.DatePrecisions);
        vocabulary.ParticipantRoles.Should().Equal(GenealogyVocabulary.ParticipantRoles);
        vocabulary.PlaceKinds.Should().Equal(GenealogyVocabulary.PlaceKinds);
        vocabulary.PointPrecisions.Should().Equal(GenealogyVocabulary.PointPrecisions);
        vocabulary.EvidenceAspects.Should().Equal(GenealogyVocabulary.EvidenceAspects);
        vocabulary.RecommendedSourceKinds.Should().Equal(GenealogyVocabulary.RecommendedSourceKinds);
    }

    private static async Task<Guid> RecordHypothesis(GenealogyApplication application, int order = 1) =>
        (await application.RecordCertainty.Execute(new RecordCertaintyCommand(
            GenealogyApplication.Owner, "HYPOTHESE", "Hypothèse", "Proposition fictive à vérifier.", order),
            CancellationToken.None)).ShouldSucceed();
}
