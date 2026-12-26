using FluentAssertions;
using Genealogie.Application.EventSourcing;
using Genealogie.Application.Genealogy;
using Genealogie.Application.Identification.IdentifyAccount;
using Genealogie.Application.Invitations;
using Genealogie.Application.Tests.Shared;
using Genealogie.Domain.Accounts;
using Genealogie.Domain.Genealogy;
using Genealogie.Domain.Invitations;
using Genealogie.Domain.Results;

namespace Genealogie.Application.Tests.Genealogy;

public sealed class PersonRemovalTests
{
    private static readonly AccountId Owner = GenealogyApplication.Owner;

    private readonly GenealogyApplication application = new();

    [Fact]
    public async Task A_person_nothing_refers_to_is_withdrawn()
    {
        var person = await application.Person("Personne Fictive");

        (await Withdraw(person)).ShouldSucceed();

        (await application.Tree()).People.Should().BeEmpty();
        (await application.LifeEvent(person)).ShouldFail().Should().Be(GenealogyErrors.MissingPerson);
    }

    [Fact]
    public async Task A_person_is_withdrawn_only_once_their_life_events_are()
    {
        var person = await application.Person("Personne Fictive");
        var birth = (await application.LifeEvent(person)).ShouldSucceed().Id;

        var refusal = (await Withdraw(person)).ShouldFail();
        refusal.Code.Should().Be(GenealogyErrors.PersonInUse.Code);
        refusal.Message.Should().Contain(birth.ToString());

        (await application.WithdrawLifeEvent.Execute(new WithdrawLifeEventCommand(Owner, birth, "Erreur."), CancellationToken.None)).ShouldSucceed();
        (await Withdraw(person)).ShouldSucceed();
    }

    [Fact]
    public async Task A_witness_or_someone_with_a_research_note_is_not_withdrawn()
    {
        var birth = (await application.LifeEvent(await application.Person("Enfant Fictif"))).ShouldSucceed().Id;
        var witness = await application.Person("Témoin Fictif");
        (await application.Participant(new Participant(Guid.Empty, birth, witness, "", "witness"))).ShouldSucceed();
        var studied = await application.Person("Personne Étudiée");
        await Note(studied);

        (await Withdraw(witness)).ShouldFail().Code.Should().Be(GenealogyErrors.PersonInUse.Code);
        (await Withdraw(studied)).ShouldFail().Code.Should().Be(GenealogyErrors.PersonInUse.Code);
    }

    [Fact]
    public async Task Removing_someone_needs_a_reason()
    {
        var (kept, absorbed) = await Duplicates();

        (await Withdraw(kept, " ")).ShouldFail().Should().Be(GenealogyErrors.MissingReason);
        (await Merge(kept, absorbed, reason: " ")).ShouldFail().Should().Be(GenealogyErrors.MissingReason);
    }

    [Fact]
    public async Task Unknown_people_are_neither_withdrawn_nor_merged()
    {
        var person = await application.Person("Personne Fictive");

        (await Withdraw(Guid.NewGuid())).ShouldFail().Should().Be(GenealogyErrors.MissingPerson);
        (await Merge(person, Guid.NewGuid())).ShouldFail().Should().Be(GenealogyErrors.MissingPerson);
        (await Merge(Guid.NewGuid(), person)).ShouldFail().Should().Be(GenealogyErrors.MissingPerson);
        (await Merge(person, person)).ShouldFail().Should().Be(GenealogyErrors.SamePerson);
    }

    [Fact]
    public async Task A_merge_moves_everything_about_the_absorbed_person_to_the_kept_one()
    {
        var (kept, absorbed) = await Duplicates();
        var partner = await application.Person("Conjoint Fictif");
        var keptBirth = (await application.LifeEvent(kept)).ShouldSucceed().Id;
        var otherBirth = (await application.LifeEvent(absorbed)).ShouldSucceed().Id;
        var union = (await application.Record("union", GenealogyApplication.Fact(partner, absorbed) with { Type = "marriage" })).ShouldSucceed().Id;
        var partnerBirth = (await application.LifeEvent(partner)).ShouldSucceed().Id;
        (await application.Participant(new Participant(Guid.Empty, partnerBirth, absorbed, "", "witness"))).ShouldSucceed();
        await Note(absorbed);

        var report = (await Merge(kept, absorbed)).ShouldSucceed();

        report.Absorbed.Name.Should().Be("Doublon Fictif");
        report.MovedLifeEvents.Should().Be(2);
        var tree = await application.Tree();
        tree.People.Select(person => person.Id).Should().BeEquivalentTo([kept, partner]);
        tree.LifeEvents.Where(fact => fact.Kind == "birth" && fact.PersonId == kept).Select(fact => fact.Id)
            .Should().BeEquivalentTo([keptBirth, otherBirth], "versions that disagree remain as candidates");
        tree.LifeEvents.Single(fact => fact.Id == union).RelatedIds.Should().Equal(kept);
        tree.Participants.Single().PersonId.Should().Be(kept);
        tree.Notes.Single().PersonId.Should().Be(kept);
    }

    [Fact]
    public async Task A_dry_run_reports_the_same_and_changes_nothing()
    {
        var (kept, absorbed) = await Duplicates();
        (await application.LifeEvent(absorbed)).ShouldSucceed();
        var written = application.Written.Count();

        var rehearsal = (await Merge(kept, absorbed, dryRun: true)).ShouldSucceed();

        application.Written.Should().HaveCount(written);
        rehearsal.Should().BeEquivalentTo((await Merge(kept, absorbed)).ShouldSucceed() with { DryRun = true });
    }

    [Fact]
    public async Task A_parentage_both_records_had_is_kept_once_at_its_most_certain_with_all_its_evidence()
    {
        var (kept, absorbed) = await Duplicates();
        var child = await application.Person("Enfant Fictif");
        var tentative = (await application.Parentage(kept, child, "PISTE")).ShouldSucceed();
        var attested = (await application.Parentage(absorbed, child, "ATTESTE")).ShouldSucceed();
        var source = (await application.RecordSource.Execute(new RecordSourceCommand(Owner,
            new Source(Guid.Empty, "Source Fictive", "civil_record", "public")), CancellationToken.None)).ShouldSucceed();
        (await application.AttachEvidence.Execute(
            new AttachEvidenceCommand(Owner, new Evidence(tentative, source, "supports")), CancellationToken.None)).ShouldSucceed();
        (await application.Participant(new Participant(Guid.Empty, tentative, null, "Déclarant Fictif", "witness"))).ShouldSucceed();

        var report = (await Merge(kept, absorbed)).ShouldSucceed();

        report.WithdrawnParentages.Single().Id.Should().Be(tentative);
        var tree = await application.Tree();
        tree.LifeEvents.Single().Should().Match<LifeEventView>(fact => fact.Id == attested && fact.PersonId == kept);
        tree.Evidence.Single().FactId.Should().Be(attested);
        tree.Participants.Single().LifeEventId.Should().Be(attested);
    }

    [Fact]
    public async Task A_parent_and_their_child_are_not_merged()
    {
        var (parent, child) = await Duplicates();
        var parentage = (await application.Parentage(parent, child)).ShouldSucceed();

        var refusal = (await Merge(parent, child)).ShouldFail();

        refusal.Code.Should().Be(GenealogyErrors.LinkedPeople.Code);
        refusal.Message.Should().Contain(parentage.ToString());
    }

    [Fact]
    public async Task A_grandparent_and_their_grandchild_are_not_merged()
    {
        var (grandparent, grandchild) = await Duplicates();
        var parent = await application.Person("Parent Fictif");
        (await application.Parentage(grandparent, parent)).ShouldSucceed();
        (await application.Parentage(parent, grandchild)).ShouldSucceed();

        (await Merge(grandparent, grandchild)).ShouldFail().Should().Be(GenealogyErrors.AncestryCycle);

        (await application.Tree()).People.Should().HaveCount(3);
    }

    [Fact]
    public async Task A_documentary_identity_is_not_merged_into_an_individual()
    {
        var person = await application.Person("Personne Fictive");
        var identity = (await application.RecordPerson.Execute(new RecordPersonCommand(Owner,
            new Person(Guid.Empty, "Nom Lu", "documentary_identity", "historical"), IsCorrection: false), CancellationToken.None)).ShouldSucceed();

        (await Merge(person, identity)).ShouldFail().Should().Be(GenealogyErrors.DifferentRecordKinds);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task The_preferred_record_of_the_absorbed_person_counts_only_where_the_kept_one_had_none(bool keptHasBirth)
    {
        var (kept, absorbed) = await Duplicates();
        var preferred = (await application.LifeEvent(absorbed)).ShouldSucceed().Id;
        (await application.LifeEvent(absorbed)).ShouldSucceed();
        (await application.PreferLifeEvent.Execute(new PreferLifeEventCommand(Owner, preferred), CancellationToken.None)).ShouldSucceed();
        if (keptHasBirth)
        {
            (await application.LifeEvent(kept)).ShouldSucceed();
        }

        (await Merge(kept, absorbed)).ShouldSucceed();

        (await application.Tree()).LifeEvents.Where(fact => fact.IsRetained).Select(fact => fact.Id)
            .Should().Equal(keptHasBirth ? [] : [preferred]);
    }

    [Fact]
    public async Task The_record_of_the_account_holder_is_only_ever_the_one_kept()
    {
        var (holder, duplicate) = await Duplicates();
        (await new IdentifyAccount(application.EventStore, application.Journal, application.Clock)
            .Execute(new IdentifyAccountCommand(Owner, holder), CancellationToken.None)).ShouldSucceed();

        (await Withdraw(holder)).ShouldFail().Should().Be(GenealogyErrors.PersonIsAccountHolder);
        (await Merge(duplicate, holder)).ShouldFail().Should().Be(GenealogyErrors.PersonIsAccountHolder);
        (await Merge(holder, duplicate)).ShouldSucceed();
    }

    [Fact]
    public async Task The_record_of_an_invited_relative_is_only_ever_the_one_kept()
    {
        var (relative, duplicate) = await Duplicates();
        var id = new InvitationId(Guid.NewGuid());
        application.EventStore.Seed(new TaggedEvent(
            new RelativeInvited(id, relative, EmailAddress.Create("ada@example.com").ShouldSucceed(), Owner, application.Clock.Now),
            InvitationProjection.TagsOf(id, Owner, "empreinte")));

        (await Withdraw(relative)).ShouldFail().Should().Be(GenealogyErrors.PersonIsInvited);
        (await Merge(duplicate, relative)).ShouldFail().Should().Be(GenealogyErrors.PersonIsInvited);
        (await Merge(relative, duplicate)).ShouldSucceed();
    }

    [Fact]
    public async Task Applying_a_batch_again_after_merges_does_not_bring_the_duplicates_back()
    {
        var batch = new GenealogyBatch("lot",
            People: [new BatchPerson("a", "Doublon Fictif", "person", "historical")],
            LifeEvents: [new BatchLifeEvent("naissance", new LifeEventInput("birth", "HYPOTHESE", Person: "a"))]);
        var duplicate = (await Apply(batch)).Items[0].Id;
        var (kept, last) = await Duplicates();
        (await Merge(kept, duplicate)).ShouldSucceed();
        (await Merge(last, kept)).ShouldSucceed();

        var report = await Apply(batch);

        report.Unchanged.Should().Be(2);
        report.Items[0].Id.Should().Be(last);
        (await application.Tree()).People.Should().ContainSingle();
    }

    private async Task<(Guid Kept, Guid Absorbed)> Duplicates() =>
        (await application.Person("Personne Fictive"), await application.Person("Doublon Fictif"));

    private Task<Result<Guid>> Withdraw(Guid person, string reason = "Erreur.") =>
        application.WithdrawPerson.Execute(new WithdrawPersonCommand(Owner, person, reason), CancellationToken.None);

    private Task<Result<MergeReport>> Merge(Guid kept, Guid absorbed, bool dryRun = false, string reason = "Doublon.") =>
        application.MergePeople.Execute(new MergePeopleCommand(Owner, kept, absorbed, reason, dryRun), CancellationToken.None);

    private async Task<BatchReport> Apply(GenealogyBatch batch) =>
        (await application.ApplyBatch.Execute(new ApplyGenealogyBatchCommand(Owner, batch, DryRun: false), CancellationToken.None)).ShouldSucceed();

    private async Task Note(Guid person) =>
        (await new PreserveReference(application.Journal, application.Identifiers, application.Clock).Execute(new PreserveReferenceCommand(Owner,
            new DocumentaryInput("research_note", person, Title: "Piste", Content: "Fictif.", Status: GenealogyVocabulary.ResearchNoteStatuses[0].Code)),
            CancellationToken.None)).ShouldSucceed();
}
