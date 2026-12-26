using FluentAssertions;
using Genealogie.Application.Genealogy;
using Genealogie.Application.Tests.Shared;
using Genealogie.Domain.Genealogy;

namespace Genealogie.Application.Tests.Genealogy;

public sealed class ApplyGenealogyBatchTests
{
    private readonly GenealogyApplication application = new();

    private static readonly GenealogyBatch Family = new(
        "recette-01",
        People:
        [
            new BatchPerson("a", "Personne Fictive A", "person", "historical"),
            new BatchPerson("b", "Personne Fictive B", "person", "historical"),
            new BatchPerson("c", "Personne Fictive C", "documentary_identity", "unknown"),
        ],
        LifeEvents:
        [
            Parentage("a-b", "a", "b", "ATTESTE"),
            Parentage("b-c", "b", "c", "HYPOTHESE"),
            new BatchLifeEvent("b-birth", new LifeEventInput("birth", "TEMOIGNAGE", "b", Date: new DateInput("vers 1842", "1842", "approx_year"),
                Location: new LocationInput(Wording: "Ville-Exemple"))),
        ]);

    private static BatchLifeEvent Parentage(string key, string parent, string child, string certainty) =>
        new(key, new LifeEventInput("parentage", certainty, parent, [child]));

    [Fact]
    public async Task A_dry_run_reports_what_would_be_created_and_writes_nothing()
    {
        var report = (await Run(Family, dryRun: true)).ShouldSucceed();

        report.DryRun.Should().BeTrue();
        report.Created.Should().Be(6);
        report.Items.Should().OnlyContain(item => item.Outcome == BatchOutcome.Created);
        application.Written.Should().BeEmpty();
    }

    [Fact]
    public async Task Applying_records_people_and_life_events_in_a_single_append()
    {
        var report = (await Run(Family)).ShouldSucceed();

        report.DryRun.Should().BeFalse();
        report.Created.Should().Be(6);
        var tree = await application.Tree();
        tree.People.Select(person => person.Name).Should().BeEquivalentTo("Personne Fictive A", "Personne Fictive B", "Personne Fictive C");
        tree.LifeEvents.Should().HaveCount(3);
        tree.LifeEvents.Single(lifeEvent => lifeEvent.Kind == "birth").Certainty.Should().Be("TEMOIGNAGE");
        application.Written.Should().HaveCount(6);
    }

    [Fact]
    public async Task A_person_given_in_parts_is_named_after_them_and_unchanged_when_applied_again()
    {
        var batch = new GenealogyBatch("recette-06", People:
            [new BatchPerson("a", "", "person", "historical", GivenName: "Ada ", OtherGivenNames: "Marie", Surname: "Fictive")]);

        (await Run(batch)).ShouldSucceed().Created.Should().Be(1);
        (await Run(batch)).ShouldSucceed().Unchanged.Should().Be(1);

        (await application.Tree()).People.Should().ContainSingle(person => person.Name == "Ada Fictive" && person.Surname == "Fictive");
    }

    [Fact]
    public async Task The_report_of_a_dry_run_matches_the_report_of_the_apply()
    {
        var preview = (await Run(Family, dryRun: true)).ShouldSucceed();

        var applied = (await Run(Family)).ShouldSucceed();

        applied.Items.Should().Equal(preview.Items);
    }

    [Fact]
    public async Task Applying_the_same_batch_again_changes_nothing()
    {
        await Run(Family);
        var appended = application.Written.Count();

        var report = (await Run(Family)).ShouldSucceed();

        report.Created.Should().Be(0);
        report.Unchanged.Should().Be(6);
        application.Written.Should().HaveCount(appended);
    }

    [Fact]
    public async Task Invalid_items_are_rejected_with_their_reason_and_the_others_are_applied()
    {
        var batch = Family with
        {
            LifeEvents =
            [
                .. Family.LifeEvents!,
                Parentage("self", "a", "a", "ATTESTE"),
                Parentage("cycle", "c", "a", "HYPOTHESE"),
                Parentage("duplicate", "a", "b", "PISTE"),
                Parentage("vague", "a", "c", "CERTAIN"),
            ],
        };

        var report = (await Run(batch)).ShouldSucceed();

        report.Created.Should().Be(6);
        Rejection(report, "self").Should().Be(GenealogyErrors.SelfParentage.Code);
        Rejection(report, "cycle").Should().Be(GenealogyErrors.AncestryCycle.Code);
        Rejection(report, "duplicate").Should().Be(GenealogyErrors.DuplicateParentage.Code);
        Rejection(report, "vague").Should().Be(GenealogyErrors.UnknownCertainty.Code);
        (await application.Tree()).LifeEvents.Should().HaveCount(3);
    }

    [Fact]
    public async Task An_item_that_refers_to_a_rejected_person_is_rejected_too()
    {
        var batch = new GenealogyBatch("recette-02",
            People: [new BatchPerson("a", "Personne Fictive A", "person", "historical"), new BatchPerson("x", "", "person", "historical")],
            LifeEvents: [Parentage("a-x", "a", "x", "ATTESTE")]);

        var report = (await Run(batch)).ShouldSucceed();

        Rejection(report, "x").Should().Be(GenealogyErrors.InvalidPerson.Code);
        Rejection(report, "a-x").Should().Be(GenealogyErrors.MissingPerson.Code);
        (await application.Tree()).People.Should().ContainSingle();
    }

    [Fact]
    public async Task A_batch_can_link_its_people_to_people_already_recorded()
    {
        var known = await application.Person("Personne Fictive Connue");
        var batch = new GenealogyBatch("recette-03",
            People: [new BatchPerson("child", "Personne Fictive Enfant", "person", "historical")],
            LifeEvents: [Parentage("known-child", known.ToString(), "child", "ATTESTE")]);

        (await Run(batch)).ShouldSucceed().Created.Should().Be(2);

        (await application.Tree()).LifeEvents.Should().ContainSingle(parentage => parentage.PersonId == known);
    }

    [Fact]
    public async Task Reusing_an_item_key_with_different_content_is_a_rejected_conflict()
    {
        await Run(Family);
        var changed = Family with
        {
            People = [Family.People![0] with { Name = "Personne Fictive A renommée" }, .. Family.People.Skip(1)],
        };

        var report = (await Run(changed)).ShouldSucceed();

        Rejection(report, "a").Should().Be(GenealogyErrors.BatchConflict.Code);
        (await application.Tree()).People.Should().Contain(person => person.Name == "Personne Fictive A");
    }

    [Fact]
    public async Task A_batch_records_a_documented_union_whose_items_refer_to_each_other_by_key()
    {
        var batch = Family with
        {
            Places = [new BatchPlace("town", new PlaceInput("Ville-Exemple", "commune", "France", "00000", 48.5, -0.5, "commune"))],
            Sources = [new BatchSource("act", new SourceInput("Registre fictif", "acte", "public"))],
            LifeEvents =
            [
                new BatchLifeEvent("wedding", new LifeEventInput("union", "ATTESTE", "a", ["b"], "marriage", Location: new LocationInput("town"))),
                new BatchLifeEvent("divorce", new LifeEventInput("union_end", "ATTESTE", Type: "divorce", Union: "wedding")),
            ],
            Participants = [new BatchParticipant("witness", new ParticipantInput("wedding", "witness", "c"))],
            Evidence = [new BatchEvidence("proof", new EvidenceInput("wedding", "act", "supports", Citation: "acte 12"))],
        };

        var report = (await Run(batch)).ShouldSucceed();
        var again = (await Run(batch)).ShouldSucceed();

        report.Created.Should().Be(9);
        report.Items.Single(item => item.Key == "act").Warning.Should().Contain("acte");
        again.Unchanged.Should().Be(9);
        var tree = await application.Tree();
        var union = tree.LifeEvents.Single(item => item.Kind == "union");
        union.Location!.PlaceId.Should().Be(tree.Places.Single().Id);
        tree.LifeEvents.Single(item => item.Kind == "union_end").UnionId.Should().Be(union.Id);
        tree.Participants.Single().LifeEventId.Should().Be(union.Id);
        tree.Evidence.Single().FactId.Should().Be(union.Id);
    }

    [Fact]
    public async Task A_rejection_explains_the_accepted_values()
    {
        var batch = new GenealogyBatch("recette-05", People: [new BatchPerson("x", "Personne Fictive X", "human", "historical")]);

        var report = (await Run(batch)).ShouldSucceed();

        report.Items.Single().Message.Should().Contain(GenealogyVocabulary.RecordKindCodes);
    }

    [Fact]
    public async Task A_rejection_for_an_unknown_certainty_lists_the_recorded_levels()
    {
        var batch = Family with { LifeEvents = [Parentage("a-b", "a", "b", "CERTAIN")] };

        var report = (await Run(batch)).ShouldSucceed();

        report.Items.Single(item => item.Key == "a-b").Message.Should().Contain(string.Join(", ", GenealogyApplication.Certainties));
    }

    [Fact]
    public async Task A_batch_without_a_key_is_refused_whole()
    {
        (await Run(Family with { BatchKey = " " })).ShouldFail().Should().Be(GenealogyErrors.InvalidBatch);
    }

    [Fact]
    public async Task A_batch_with_the_same_item_key_twice_is_refused_whole()
    {
        var batch = Family with { People = [.. Family.People!, new BatchPerson("a", "Personne Fictive Bis", "person", "historical")] };

        (await Run(batch)).ShouldFail().Should().Be(GenealogyErrors.InvalidBatch);
        application.Written.Should().BeEmpty();
    }

    [Fact]
    public async Task A_batch_over_the_item_limit_is_refused_whole()
    {
        var people = Enumerable.Range(0, ApplyGenealogyBatch.MaximumItems + 1)
            .Select(index => new BatchPerson($"p{index}", $"Personne Fictive {index}", "person", "historical")).ToArray();

        (await Run(new GenealogyBatch("recette-04", People: people))).ShouldFail().Should().Be(GenealogyErrors.InvalidBatch);
    }

    private Task<Domain.Results.Result<BatchReport>> Run(GenealogyBatch batch, bool dryRun = false) =>
        application.ApplyBatch.Execute(new ApplyGenealogyBatchCommand(GenealogyApplication.Owner, batch, dryRun), CancellationToken.None);

    private static string? Rejection(BatchReport report, string key)
    {
        var item = report.Items.Single(entry => entry.Key == key);
        item.Outcome.Should().Be(BatchOutcome.Rejected);
        return item.Error;
    }
}
