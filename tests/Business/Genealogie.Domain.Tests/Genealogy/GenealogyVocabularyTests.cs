using FluentAssertions;
using Genealogie.Domain.Genealogy;
using Genealogie.Domain.Tests.Shared;
using static Genealogie.Domain.Genealogy.GenealogyVocabulary;

namespace Genealogie.Domain.Tests.Genealogy;

public sealed class GenealogyVocabularyTests
{
    private static readonly Guid Ada = Guid.Parse("10000000-0000-0000-0000-000000000001");

    public static TheoryData<string, string> Constants => new()
    {
        { RecordKindCodes, RecordKinds.Codes() },
        { PrivacyCodes, Privacy.Codes() },
        { EvidenceRoleCodes, EvidenceRoles.Codes() },
        { EvidenceAspectCodes, EvidenceAspects.Codes() },
        { LifeEventKindCodes, string.Join(", ", LifeEventKinds.Select(term => term.Code)) },
        { UnionTypeCodes, UnionTypes.Codes() },
        { UnionEndTypeCodes, UnionEndTypes.Codes() },
        { BurialTypeCodes, BurialTypes.Codes() },
        { AdoptionTypeCodes, AdoptionTypes.Codes() },
        { ParticipantRoleCodes, ParticipantRoles.Codes() },
        { PlaceKindCodes, PlaceKinds.Codes() },
        { PointPrecisionCodes, PointPrecisions.Codes() },
        { AccessLevelCodes, SourceAccessLevels.Codes() },
        { ReferenceKindCodes, DocumentaryReferenceKinds.Codes() },
        { ResearchNoteStatusCodes, ResearchNoteStatuses.Codes() },
    };

    [Theory]
    [MemberData(nameof(Constants))]
    public void Each_list_of_codes_given_to_assistants_matches_its_vocabulary(string constant, string vocabulary)
    {
        constant.Should().Be(vocabulary);
    }

    [Fact]
    public void The_date_precisions_given_to_assistants_name_each_precision_with_its_format()
    {
        foreach (var precision in DatePrecisions)
        {
            DatePrecisionCodes.Should().Contain($"{precision.Code} ({precision.Format})");
        }
    }

    [Fact]
    public void The_example_of_each_date_precision_is_a_valid_date()
    {
        var state = StateWithAda("ATTESTE");

        foreach (var precision in DatePrecisions)
        {
            state.CheckLifeEvent(Fact(precision.Example, precision.Code)).ShouldSucceed();
        }
    }

    [Fact]
    public void A_date_that_does_not_match_its_precision_is_refused_with_the_accepted_formats()
    {
        var error = StateWithAda("ATTESTE").CheckLifeEvent(Fact("12/03/1842", "day")).ShouldFail();

        error.Code.Should().Be(GenealogyErrors.InvalidDate.Code);
        error.Message.Should().Contain(DatePrecisionCodes);
    }

    [Fact]
    public void An_invalid_person_is_refused_with_the_accepted_kinds_and_privacy_levels()
    {
        var error = GenealogyState.CheckPerson(new Person(Ada, "Personne Fictive", "human", Historical)).ShouldFail();

        error.Message.Should().Contain(RecordKindCodes).And.Contain(PrivacyCodes);
    }

    [Fact]
    public void An_invalid_source_is_refused_with_the_accepted_access_levels()
    {
        GenealogyState.CheckSource(new Source(Ada, "Source Fictive", "civil_record", "secret"))
            .ShouldFail().Message.Should().Contain(AccessLevelCodes);
    }

    [Fact]
    public void An_invalid_evidence_role_is_refused_with_the_accepted_roles()
    {
        GenealogyErrors.InvalidEvidence.Message.Should().Contain(EvidenceRoleCodes);
    }

    [Fact]
    public void An_unknown_certainty_is_refused_with_the_recorded_levels()
    {
        var error = StateWithAda("ATTESTE", "HYPOTHESE").CheckLifeEvent(Fact("1842", "year", certainty: "CERTAIN")).ShouldFail();

        error.Code.Should().Be(GenealogyErrors.UnknownCertainty.Code);
        error.Message.Should().Contain("ATTESTE, HYPOTHESE");
    }

    [Fact]
    public void Without_any_recorded_certainty_a_life_event_is_refused_with_how_to_create_one()
    {
        var error = StateWithAda().CheckLifeEvent(Fact("1842", "year", certainty: "HYPOTHESE")).ShouldFail();

        error.Code.Should().Be(GenealogyErrors.UnknownCertainty.Code);
        error.Message.Should().Contain(NoCertaintyRecorded);
    }

    [Fact]
    public void Every_kind_of_life_event_has_its_own_event()
    {
        var details = new LifeEventDetails(Guid.NewGuid(), Ada, null, null, "ATTESTE");

        LifeEventKinds.Select(kind => new LifeEvent(kind.Code, details).Recorded(new(Ada), DateTimeOffset.UnixEpoch).Kind)
            .Should().Equal(LifeEventKinds.Select(kind => kind.Code));
    }

    [Fact]
    public void Another_source_kind_is_kept_with_a_warning()
    {
        SourceKindWarning("civil_record").Should().BeNull();
        SourceKindWarning("acte").Should().Contain("acte");
    }

    private static GenealogyState StateWithAda(params string[] certainties)
    {
        var state = new GenealogyState();
        state.People[Ada] = new Person(Ada, "Personne Fictive", PersonKind, Historical);
        foreach (var (code, order) in certainties.Select((code, order) => (code, order)))
        {
            state.Certainties[code] = new Certainty(Guid.NewGuid(), code, code, "Définition fictive.", order);
        }
        return state;
    }

    private static LifeEvent Fact(string date, string precision, string certainty = "ATTESTE") =>
        new(Birth, new LifeEventDetails(Guid.NewGuid(), Ada, new HistoricalDate(date, date, precision), null, certainty));
}
