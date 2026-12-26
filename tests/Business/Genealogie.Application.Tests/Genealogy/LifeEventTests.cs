using FluentAssertions;
using Genealogie.Application.Genealogy;
using Genealogie.Application.Tests.Shared;
using Genealogie.Domain.Genealogy;

namespace Genealogie.Application.Tests.Genealogy;

public sealed class LifeEventTests
{
    private static readonly Place Town = new(Guid.Empty, "Ville-Fictive", "commune", "Département Fictif, France", "00000", 48.5, -0.5, "commune");

    private readonly GenealogyApplication application = new();

    [Theory]
    [InlineData("birth", typeof(BirthRecorded))]
    [InlineData("baptism", typeof(BaptismRecorded))]
    [InlineData("death", typeof(DeathRecorded))]
    [InlineData("cremation", typeof(CremationRecorded))]
    public async Task Each_kind_of_life_event_is_recorded_as_its_own_event(string kind, Type expected)
    {
        var person = await application.Person("Personne Fictive A");

        (await application.LifeEvent(person, kind)).ShouldSucceed();

        application.Written.Last().Event.Should().BeOfType(expected);
        (await application.Tree()).LifeEvents.Should().ContainSingle(item => item.Kind == kind && item.PersonId == person);
    }

    [Fact]
    public async Task A_life_event_keeps_its_date_place_and_note()
    {
        var person = await application.Person("Personne Fictive A");
        var place = (await application.Place(Town)).ShouldSucceed();
        var date = new HistoricalDate("le douze mars", "1842-03-12", "day", "ATTESTE");
        var location = new Location(place, "la Ville Fictive", "rue Fictive", "PISTE");

        await application.LifeEvent(person, date: date, location: location, note: "Note fictive.");

        var birth = (await application.Tree()).LifeEvents.Single();
        birth.Date.Should().Be(date);
        birth.Location.Should().Be(location);
        birth.Note.Should().Be("Note fictive.");
    }

    [Fact]
    public async Task An_unknown_kind_person_place_certainty_or_date_is_refused()
    {
        var person = await application.Person("Personne Fictive A");

        (await application.LifeEvent(person, "wedding")).ShouldFail().Should().Be(GenealogyErrors.InvalidLifeEventKind);
        (await application.LifeEvent(Guid.NewGuid())).ShouldFail().Should().Be(GenealogyErrors.MissingPerson);
        (await application.LifeEvent(person, location: new Location(Guid.NewGuid()))).ShouldFail().Should().Be(GenealogyErrors.MissingPlace);
        (await application.LifeEvent(person, location: new Location(null))).ShouldFail().Should().Be(GenealogyErrors.InvalidLocation);
        (await application.LifeEvent(person, certainty: "CERTAIN")).ShouldFail().Code.Should().Be(GenealogyErrors.UnknownCertainty.Code);
        (await application.LifeEvent(person, date: new HistoricalDate("1842", "1842", "day"))).ShouldFail().Should().Be(GenealogyErrors.InvalidDate);
        (await application.LifeEvent(person, date: new HistoricalDate(""))).ShouldFail().Should().Be(GenealogyErrors.InvalidDate);
    }

    [Fact]
    public async Task The_most_certain_of_several_candidate_births_is_retained()
    {
        var person = await application.Person("Personne Fictive A");
        var likely = (await application.LifeEvent(person, certainty: "ATTESTE")).ShouldSucceed().Id;
        await application.LifeEvent(person, certainty: "PISTE");

        (await application.Tree()).LifeEvents.Should().HaveCount(2)
            .And.ContainSingle(item => item.IsRetained).Which.Id.Should().Be(likely);
    }

    [Fact]
    public async Task No_candidate_is_retained_when_they_are_equally_certain_until_one_is_preferred()
    {
        var person = await application.Person("Personne Fictive A");
        await application.LifeEvent(person);
        var second = (await application.LifeEvent(person)).ShouldSucceed().Id;
        (await application.Tree()).LifeEvents.Should().NotContain(item => item.IsRetained);

        await application.PreferLifeEvent.Execute(new PreferLifeEventCommand(GenealogyApplication.Owner, second), CancellationToken.None);

        (await application.Tree()).LifeEvents.Should().ContainSingle(item => item.IsRetained).Which.Id.Should().Be(second);
    }

    [Fact]
    public async Task A_candidate_ruled_out_stays_visible_with_its_reason_and_is_no_longer_retained()
    {
        var person = await application.Person("Personne Fictive A");
        var first = (await application.LifeEvent(person, certainty: "ATTESTE")).ShouldSucceed().Id;
        var second = (await application.LifeEvent(person, certainty: "PISTE")).ShouldSucceed().Id;
        await application.PreferLifeEvent.Execute(new PreferLifeEventCommand(GenealogyApplication.Owner, first), CancellationToken.None);

        (await RuleOut(first, "Homonyme.")).ShouldSucceed();

        var lifeEvents = (await application.Tree()).LifeEvents;
        lifeEvents.Single(item => item.Id == first).Should().Match<LifeEventView>(item => item.IsRuledOut && !item.IsRetained && item.RuledOutReason == "Homonyme.");
        lifeEvents.Single(item => item.Id == second).IsRetained.Should().BeTrue();
    }

    [Fact]
    public async Task A_candidate_ruled_out_cannot_be_preferred_until_it_is_reopened()
    {
        var person = await application.Person("Personne Fictive A");
        var birth = (await application.LifeEvent(person)).ShouldSucceed().Id;
        await RuleOut(birth, "Homonyme.");
        var prefer = new PreferLifeEventCommand(GenealogyApplication.Owner, birth);
        (await application.PreferLifeEvent.Execute(prefer, CancellationToken.None)).ShouldFail().Should().Be(GenealogyErrors.RuledOutLifeEvent);

        (await application.ReopenLifeEvent.Execute(new ReopenLifeEventCommand(GenealogyApplication.Owner, birth), CancellationToken.None)).ShouldSucceed();

        (await application.PreferLifeEvent.Execute(prefer, CancellationToken.None)).ShouldSucceed();
    }

    [Fact]
    public async Task Ruling_out_needs_a_reason()
    {
        var birth = (await application.LifeEvent(await application.Person("Personne Fictive A"))).ShouldSucceed().Id;

        (await RuleOut(birth, " ")).ShouldFail().Should().Be(GenealogyErrors.MissingReason);
    }

    [Fact]
    public async Task A_withdrawn_life_event_disappears_with_its_participants_and_evidence()
    {
        var birth = (await application.LifeEvent(await application.Person("Personne Fictive A"))).ShouldSucceed().Id;
        await application.Participant(new Participant(Guid.Empty, birth, null, "Témoin Fictif", "witness"));
        await Attach(birth, await Source());

        (await application.WithdrawLifeEvent.Execute(
            new WithdrawLifeEventCommand(GenealogyApplication.Owner, birth, "Erreur de saisie."), CancellationToken.None)).ShouldSucceed();

        var tree = await application.Tree();
        tree.LifeEvents.Should().BeEmpty();
        tree.Participants.Should().BeEmpty();
        tree.Evidence.Should().BeEmpty();
    }

    [Fact]
    public async Task A_correction_replaces_the_life_event_but_cannot_change_its_kind()
    {
        var person = await application.Person("Personne Fictive A");
        var birth = (await application.LifeEvent(person)).ShouldSucceed().Id;
        var corrected = new LifeEvent("birth", new LifeEventDetails(birth, person, new HistoricalDate("1843", "1843", "year"), null, "ATTESTE"));

        (await Correct(corrected)).ShouldSucceed();
        (await Correct(corrected with { Kind = "death" })).ShouldFail().Should().Be(GenealogyErrors.MissingLifeEvent);

        (await application.Tree()).LifeEvents.Should().ContainSingle().Which.Date!.Value.Should().Be("1843");
    }

    [Theory]
    [InlineData("1841", "year", true)]
    [InlineData("1842", "year", false)]
    [InlineData("1841", "approx_year", false)]
    [InlineData("1842-03-12", "before_day", true)]
    [InlineData("1841", "after_year", false)]
    public async Task A_death_that_can_only_precede_the_birth_is_kept_with_a_warning(string value, string precision, bool warns)
    {
        var person = await application.Person("Personne Fictive A");
        await application.LifeEvent(person, date: new HistoricalDate("", "1842-03-13", "day"));

        var death = (await application.LifeEvent(person, "death", date: new HistoricalDate("", value, precision))).ShouldSucceed();

        death.Warnings.Should().HaveCount(warns ? 1 : 0);
    }

    [Fact]
    public async Task The_same_place_is_not_recorded_twice_whatever_its_spelling()
    {
        await application.Place(Town);

        (await application.Place(Town with { Name = "ville fictive" })).ShouldFail().Code.Should().Be(GenealogyErrors.DuplicatePlace.Code);
        (await application.Place(Town with { Within = "Autre Département, France" })).ShouldSucceed();
    }

    [Fact]
    public async Task The_coordinates_of_a_place_are_complete_and_on_earth_or_absent()
    {
        (await application.Place(Town with { Longitude = null })).ShouldFail().Should().Be(GenealogyErrors.InvalidCoordinates);
        (await application.Place(Town with { PointPrecision = null })).ShouldFail().Should().Be(GenealogyErrors.InvalidCoordinates);
        (await application.Place(Town with { Latitude = 91 })).ShouldFail().Should().Be(GenealogyErrors.InvalidCoordinates);
        (await application.Place(Town with { Latitude = double.NaN })).ShouldFail().Should().Be(GenealogyErrors.InvalidCoordinates);
        (await application.Place(Town with { Latitude = null, Longitude = null, PointPrecision = null })).ShouldSucceed();
    }

    [Fact]
    public async Task A_participant_known_by_name_can_be_matched_to_a_person_later()
    {
        var birth = (await application.LifeEvent(await application.Person("Personne Fictive A"))).ShouldSucceed().Id;
        var named = new Participant(Guid.Empty, birth, null, "B. Fictif", "godfather");
        var id = (await application.Participant(named)).ShouldSucceed();
        var person = await application.Person("Personne Fictive B");

        (await application.RecordParticipant.Execute(new RecordParticipantCommand(GenealogyApplication.Owner,
            named with { Id = id, PersonId = person }, IsCorrection: true), CancellationToken.None)).ShouldSucceed();

        (await application.Tree()).Participants.Should().ContainSingle().Which.Should().Match<Participant>(item => item.PersonId == person && item.Name == "B. Fictif");
    }

    [Fact]
    public async Task A_participant_needs_someone_and_a_known_role()
    {
        var birth = (await application.LifeEvent(await application.Person("Personne Fictive A"))).ShouldSucceed().Id;

        (await application.Participant(new Participant(Guid.Empty, birth, null, "", "witness"))).ShouldFail().Should().Be(GenealogyErrors.InvalidParticipant);
        (await application.Participant(new Participant(Guid.Empty, birth, null, "B. Fictif", "cousin"))).ShouldFail().Should().Be(GenealogyErrors.InvalidParticipant);
    }

    [Fact]
    public async Task A_withdrawn_participant_disappears()
    {
        var birth = (await application.LifeEvent(await application.Person("Personne Fictive A"))).ShouldSucceed().Id;
        var id = (await application.Participant(new Participant(Guid.Empty, birth, null, "B. Fictif", "witness"))).ShouldSucceed();

        (await application.WithdrawParticipant.Execute(
            new WithdrawParticipantCommand(GenealogyApplication.Owner, id, "Mauvaise lecture."), CancellationToken.None)).ShouldSucceed();

        (await application.Tree()).Participants.Should().BeEmpty();
    }

    [Fact]
    public async Task One_source_can_back_a_life_event_at_several_citations_but_not_twice_at_the_same_one()
    {
        var birth = (await application.LifeEvent(await application.Person("Personne Fictive A"))).ShouldSucceed().Id;
        var source = await Source();

        (await Attach(birth, source, "acte 12")).ShouldSucceed();
        (await Attach(birth, source, "acte 13")).ShouldSucceed();
        (await Attach(birth, source, "acte 12")).ShouldFail().Should().Be(GenealogyErrors.DuplicateEvidence);
    }

    [Fact]
    public async Task Withdrawn_evidence_disappears_without_its_life_event()
    {
        var birth = (await application.LifeEvent(await application.Person("Personne Fictive A"))).ShouldSucceed().Id;
        var source = await Source();
        await Attach(birth, source, "acte 12");

        (await application.WithdrawEvidence.Execute(new WithdrawEvidenceCommand(GenealogyApplication.Owner,
            new EvidenceKey(birth, source, "supports", "whole", "acte 12"), "Mauvais acte."), CancellationToken.None)).ShouldSucceed();

        var tree = await application.Tree();
        tree.Evidence.Should().BeEmpty();
        tree.LifeEvents.Should().ContainSingle();
    }

    private Task<Domain.Results.Result<Guid>> RuleOut(Guid id, string reason) =>
        application.RuleOutLifeEvent.Execute(new RuleOutLifeEventCommand(GenealogyApplication.Owner, id, reason), CancellationToken.None);

    private Task<Domain.Results.Result<SavedLifeEvent>> Correct(LifeEvent lifeEvent) =>
        application.RecordLifeEvent.Execute(new RecordLifeEventCommand(GenealogyApplication.Owner, lifeEvent, IsCorrection: true), CancellationToken.None);

    private async Task<Guid> Source() =>
        (await application.RecordSource.Execute(new RecordSourceCommand(GenealogyApplication.Owner,
            new Source(Guid.Empty, "Registre fictif", "civil_record", "public")), CancellationToken.None)).ShouldSucceed();

    private Task<Domain.Results.Result<Guid>> Attach(Guid fact, Guid source, string citation = "") =>
        application.AttachEvidence.Execute(new AttachEvidenceCommand(GenealogyApplication.Owner,
            new Evidence(fact, source, "supports", Citation: citation)), CancellationToken.None);
}
