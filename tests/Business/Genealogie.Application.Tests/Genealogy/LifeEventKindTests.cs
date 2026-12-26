using FluentAssertions;
using Genealogie.Application.Genealogy;
using Genealogie.Application.Tests.Shared;
using Genealogie.Domain.Genealogy;
using static Genealogie.Application.Tests.Shared.GenealogyApplication;

namespace Genealogie.Application.Tests.Genealogy;

public sealed class LifeEventKindTests
{
    private readonly GenealogyApplication application = new();
    private readonly Location somewhere = new(null, "Ville-Exemple");

    [Theory]
    [InlineData("marriage")]
    [InlineData("civil_partnership")]
    [InlineData("cohabitation")]
    [InlineData("affair")]
    [InlineData("unknown")]
    public async Task Any_nature_of_union_is_recorded_between_two_people(string type)
    {
        var (first, second) = await Couple();

        (await application.Record("union", Fact(first, second) with { Type = type })).ShouldSucceed();

        application.Written.Last().Event.Should().BeOfType<UnionRecorded>();
        (await application.Tree()).LifeEvents.Single().Should().Match<LifeEventView>(item =>
            item.Type == type && item.PersonId == first && item.RelatedIds.Single() == second);
    }

    [Fact]
    public async Task A_union_needs_two_different_people_and_a_known_nature()
    {
        var (first, second) = await Couple();

        await Refused("union", Fact(first) with { Type = "marriage" });
        await Refused("union", Fact(first, first) with { Type = "marriage" });
        await Refused("union", Fact(first, second));
        await Refused("union", Fact(first, second) with { Type = "divorce" });
    }

    [Fact]
    public async Task A_union_tells_the_surname_each_partner_used_until_it_is_ruled_out()
    {
        var (first, second) = await Couple();
        var union = (await application.Record("union",
            Fact(first, second) with { Type = "marriage", PartnerUsedSurname = "Exemple" })).ShouldSucceed().Id;

        var tree = await application.Tree();
        tree.UsedSurnamesOf(first).Should().BeEmpty();
        tree.UsedSurnamesOf(second).Should().Equal("Exemple");

        (await application.RuleOutLifeEvent.Execute(new RuleOutLifeEventCommand(Owner, union, "Homonyme."), CancellationToken.None)).ShouldSucceed();
        (await application.Tree()).UsedSurnamesOf(second).Should().BeEmpty();
    }

    [Fact]
    public async Task Only_a_union_gives_a_surname_to_use()
    {
        var (first, second) = await Couple();

        await Refused("sibling", Fact(first, second) with { PartnerUsedSurname = "Exemple" });
        await Refused("birth", Fact(first) with { PersonUsedSurname = "Exemple" });
    }

    [Fact]
    public async Task The_end_of_a_union_concerns_its_partners_and_goes_with_it()
    {
        var (first, second) = await Couple();
        var union = (await application.Record("union", Fact(first, second) with { Type = "marriage" })).ShouldSucceed().Id;

        (await application.Record("union_end", Fact(Guid.Empty) with { Type = "divorce", UnionId = union })).ShouldSucceed();

        (await application.Tree()).LifeEvents.Single(item => item.Kind == "union_end").Should().Match<LifeEventView>(item =>
            item.UnionId == union && item.PersonId == first && item.RelatedIds.Single() == second);
        await application.WithdrawLifeEvent.Execute(new WithdrawLifeEventCommand(Owner, union, "Erreur."), CancellationToken.None);
        (await application.Tree()).LifeEvents.Should().BeEmpty();
    }

    [Fact]
    public async Task The_end_of_something_that_is_not_a_union_is_refused()
    {
        var birth = (await application.LifeEvent(await application.Person("Personne Fictive A"))).ShouldSucceed().Id;

        (await application.Record("union_end", Fact(Guid.Empty) with { Type = "divorce", UnionId = birth }))
            .ShouldFail().Should().Be(GenealogyErrors.MissingUnion);
        (await application.Record("union_end", Fact(Guid.Empty) with { Type = "divorce" })).ShouldFail().Should().Be(GenealogyErrors.MissingUnion);
    }

    [Fact]
    public async Task A_household_moves_from_one_place_to_another()
    {
        var (first, second) = await Couple();
        var origin = new Location(null, "Hameau-Exemple");

        (await application.Record("move", Fact(first, second) with { Location = somewhere, Origin = origin })).ShouldSucceed();

        (await application.Tree()).LifeEvents.Single().Should().Match<LifeEventView>(item => item.Location == somewhere && item.Origin == origin);
        await Refused("move", Fact(first) with { Origin = origin });
    }

    [Fact]
    public async Task A_residence_has_a_place_and_possibly_an_end_which_a_birth_has_not()
    {
        var person = await application.Person("Personne Fictive A");
        var end = new HistoricalDate("", "1890", "year");

        (await application.Record("residence", Fact(person) with { Location = somewhere, EndDate = end })).ShouldSucceed();

        await Refused("residence", Fact(person));
        await Refused("birth", Fact(person) with { EndDate = end });
        await Refused("birth", Fact(person) with { Origin = somewhere });
    }

    [Fact]
    public async Task An_end_before_the_start_gives_a_warning()
    {
        var person = await application.Person("Personne Fictive A");

        (await application.Record("occupation", Fact(person) with
        {
            Text = "Tisserand fictif",
            Date = new HistoricalDate("", "1880", "year"),
            EndDate = new HistoricalDate("", "1870", "year"),
        })).ShouldSucceed().Warnings.Should().ContainSingle();
    }

    [Theory]
    [InlineData("grave")]
    [InlineData("columbarium")]
    [InlineData("scattering")]
    [InlineData("kept_by_family")]
    [InlineData("lost")]
    [InlineData("unknown")]
    public async Task A_burial_tells_what_the_resting_place_is(string type)
    {
        var person = await application.Person("Personne Fictive A");

        (await application.Record("burial", Fact(person) with { Type = type })).ShouldSucceed();

        application.Written.Last().Event.Should().BeOfType<BurialRecorded>();
        (await application.Tree()).LifeEvents.Single().Type.Should().Be(type);
        await Refused("burial", Fact(person));
        await Refused("burial", Fact(person) with { Type = "cremation" });
    }

    [Fact]
    public async Task A_cremation_and_the_scattering_of_the_ashes_are_both_retained_at_their_own_place()
    {
        var person = await application.Person("Personne Fictive A");
        var elsewhere = new Location(null, "Plage-Exemple");

        await application.Record("cremation", Fact(person) with { Location = somewhere });
        await application.Record("burial", Fact(person) with { Type = "scattering", Location = elsewhere });

        (await application.Tree()).LifeEvents.Should().OnlyContain(item => item.IsRetained)
            .And.Subject.Select(item => item.Location).Should().Equal(somewhere, elsewhere);
    }

    [Fact]
    public async Task Moving_the_remains_leaves_the_burial_retained()
    {
        var person = await application.Person("Personne Fictive A");
        var vault = new Location(null, "Caveau-Exemple");
        await application.Record("burial", Fact(person) with { Type = "grave", Location = somewhere });

        (await application.Record("burial_transfer", Fact(person) with { Origin = somewhere, Location = vault })).ShouldSucceed();

        application.Written.Last().Event.Should().BeOfType<BurialTransferred>();
        (await application.Tree()).LifeEvents.Single(item => item.Kind == "burial").IsRetained.Should().BeTrue();
        await Refused("burial_transfer", Fact(person) with { Origin = somewhere });
    }

    [Theory]
    [InlineData("occupation", typeof(OccupationRecorded))]
    [InlineData("name_variant", typeof(NameVariantRecorded))]
    [InlineData("other", typeof(OtherLifeEventRecorded))]
    public async Task A_worded_fact_needs_its_text(string kind, Type expected)
    {
        var person = await application.Person("Personne Fictive A");

        (await application.Record(kind, Fact(person) with { Text = "Texte fictif" })).ShouldSucceed();

        application.Written.Last().Event.Should().BeOfType(expected);
        await Refused(kind, Fact(person));
    }

    [Fact]
    public async Task A_child_is_adopted_by_one_or_two_people()
    {
        var (first, second) = await Couple();
        var child = await application.Person("Personne Fictive C");

        (await application.Record("adoption", Fact(child, first, second) with { Type = "simple" })).ShouldSucceed();

        await Refused("adoption", Fact(child) with { Type = "simple" });
    }

    [Fact]
    public async Task Two_siblings_are_linked_without_their_parents()
    {
        var (first, second) = await Couple();

        (await application.Record("sibling", Fact(first, second))).ShouldSucceed();

        application.Written.Last().Event.Should().BeOfType<SiblingRecorded>();
    }

    [Fact]
    public async Task Only_a_fact_that_happens_once_has_a_preferred_record()
    {
        var (first, second) = await Couple();
        var union = (await application.Record("union", Fact(first, second) with { Type = "affair" })).ShouldSucceed().Id;

        (await application.PreferLifeEvent.Execute(new PreferLifeEventCommand(Owner, union), CancellationToken.None))
            .ShouldFail().Should().Be(GenealogyErrors.NotACandidate);
        (await application.Tree()).LifeEvents.Single().IsRetained.Should().BeFalse();
    }

    [Fact]
    public async Task A_union_dated_before_a_birth_gives_a_warning_whichever_partner_it_contradicts()
    {
        var (first, second) = await Couple();
        await application.LifeEvent(second, date: new HistoricalDate("", "1842", "year"));

        (await application.Record("union", Fact(first, second) with { Type = "marriage", Date = new HistoricalDate("", "1830", "year") }))
            .ShouldSucceed().Warnings.Should().ContainSingle();
    }

    private async Task<(Guid First, Guid Second)> Couple() =>
        (await application.Person("Personne Fictive A"), await application.Person("Personne Fictive B"));

    private async Task Refused(string kind, LifeEventDetails details) =>
        (await application.Record(kind, details)).ShouldFail().Code.Should().Be(GenealogyErrors.InvalidLifeEvent.Code);
}
