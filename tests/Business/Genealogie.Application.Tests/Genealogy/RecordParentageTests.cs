using FluentAssertions;
using Genealogie.Application.Genealogy;
using Genealogie.Application.Tests.Shared;
using Genealogie.Domain.Genealogy;

namespace Genealogie.Application.Tests.Genealogy;

public sealed class RecordParentageTests
{
    private readonly GenealogyApplication application = new();

    [Fact]
    public async Task A_parentage_between_two_recorded_people_is_recorded()
    {
        var parent = await application.Person("Personne Fictive A");
        var child = await application.Person("Personne Fictive B");

        var parentage = (await application.Parentage(parent, child)).ShouldSucceed();

        (await application.Tree()).LifeEvents.Should().ContainSingle(recorded =>
            recorded.Id == parentage && recorded.Kind == "parentage" && recorded.PersonId == parent && recorded.RelatedIds.Single() == child);
    }

    [Fact]
    public async Task A_parentage_to_an_unknown_parent_is_refused()
    {
        var child = await application.Person("Personne Fictive B");

        (await application.Parentage(Guid.NewGuid(), child)).ShouldFail().Should().Be(GenealogyErrors.MissingPerson);
    }

    [Fact]
    public async Task A_parentage_to_an_unknown_child_is_refused()
    {
        var parent = await application.Person("Personne Fictive A");

        (await application.Parentage(parent, Guid.NewGuid())).ShouldFail().Should().Be(GenealogyErrors.MissingPerson);
    }

    [Fact]
    public async Task A_person_cannot_be_their_own_parent()
    {
        var person = await application.Person("Personne Fictive A");

        (await application.Parentage(person, person)).ShouldFail().Should().Be(GenealogyErrors.SelfParentage);
    }

    [Fact]
    public async Task The_same_parent_and_child_cannot_be_linked_twice()
    {
        var parent = await application.Person("Personne Fictive A");
        var child = await application.Person("Personne Fictive B");
        await application.Parentage(parent, child);

        (await application.Parentage(parent, child, "PISTE")).ShouldFail().Should().Be(GenealogyErrors.DuplicateParentage);
    }

    [Fact]
    public async Task A_parentage_that_would_make_a_person_their_own_ancestor_is_refused()
    {
        var grandparent = await application.Person("Personne Fictive A");
        var parent = await application.Person("Personne Fictive B");
        var child = await application.Person("Personne Fictive C");
        await application.Parentage(grandparent, parent);
        await application.Parentage(parent, child);

        (await application.Parentage(child, grandparent)).ShouldFail().Should().Be(GenealogyErrors.AncestryCycle);
    }

    [Fact]
    public async Task Competing_candidate_parents_with_different_certainties_coexist()
    {
        var first = await application.Person("Personne Fictive A");
        var second = await application.Person("Personne Fictive B");
        var child = await application.Person("Personne Fictive C");

        (await application.Parentage(first, child, "HYPOTHESE")).ShouldSucceed();
        (await application.Parentage(second, child, "DIVERGENCE")).ShouldSucceed();

        (await application.Tree()).LifeEvents.Should().HaveCount(2);
    }

    [Fact]
    public async Task A_parentage_needs_a_certainty_from_the_vocabulary()
    {
        var parent = await application.Person("Personne Fictive A");
        var child = await application.Person("Personne Fictive B");

        (await application.Parentage(parent, child, "CERTAIN")).ShouldFail().Code.Should().Be(GenealogyErrors.UnknownCertainty.Code);
    }

    [Fact]
    public async Task A_withdrawn_parentage_stays_in_history_and_can_be_recorded_again()
    {
        var parent = await application.Person("Personne Fictive A");
        var child = await application.Person("Personne Fictive B");
        var parentage = (await application.Parentage(parent, child)).ShouldSucceed();

        (await application.WithdrawLifeEvent.Execute(
            new WithdrawLifeEventCommand(GenealogyApplication.Owner, parentage, "Erreur de saisie."), CancellationToken.None)).ShouldSucceed();

        application.Written.Select(tagged => tagged.Event).Should().ContainSingle(@event => @event is ParentageRecorded);
        (await application.Tree()).LifeEvents.Should().BeEmpty();
        (await application.Parentage(parent, child)).ShouldSucceed();
    }

    [Fact]
    public async Task A_parentage_ruled_out_no_longer_prevents_the_opposite_one_but_cannot_be_reopened_against_it()
    {
        var first = await application.Person("Personne Fictive A");
        var second = await application.Person("Personne Fictive B");
        var dismissed = (await application.Parentage(first, second)).ShouldSucceed();
        await application.RuleOutLifeEvent.Execute(
            new RuleOutLifeEventCommand(GenealogyApplication.Owner, dismissed, "Sens inversé."), CancellationToken.None);

        (await application.Parentage(second, first)).ShouldSucceed();

        (await application.ReopenLifeEvent.Execute(new ReopenLifeEventCommand(GenealogyApplication.Owner, dismissed), CancellationToken.None))
            .ShouldFail().Should().Be(GenealogyErrors.AncestryCycle);
    }
}
