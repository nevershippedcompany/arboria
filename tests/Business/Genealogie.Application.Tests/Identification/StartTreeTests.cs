using System.Globalization;
using FluentAssertions;
using Genealogie.Application.Genealogy;
using Genealogie.Application.Identification.GetIdentification;
using Genealogie.Application.Identification.StartTree;
using Genealogie.Application.Tests.Shared;
using Genealogie.Domain.Accounts;
using Genealogie.Domain.Genealogy;
using Genealogie.Domain.Identification;
using Genealogie.Domain.Results;

namespace Genealogie.Application.Tests.Identification;

public sealed class StartTreeTests
{
    private static readonly Commune Ville = new("Ville-Fictive", "Orne, France", "61999", ["61990"], 48.7, -0.5);

    private static readonly StartTreeCommand Ada = new(GenealogyApplication.Owner,
        NameParts.Create("Ada", "Exemple").ShouldSucceed(), "Fictive", "Marie, Rose", new DateOnly(1990, 3, 14), new Birthplace("", Ville));

    private readonly GenealogyApplication application = new(emptyJournal: true);

    [Fact]
    public async Task The_holder_becomes_the_first_person_of_their_tree()
    {
        var id = (await Start(Ada)).ShouldSucceed();

        var person = (await application.Tree()).People.Should().ContainSingle().Subject;
        person.Should().Be(new Person(id, "Ada Fictive", "person", "private_only", "", "Ada", "Marie Rose", "Fictive"));
        (await new GetIdentification(application.EventStore, application.Journal)
            .Execute(new GetIdentificationQuery(GenealogyApplication.Owner), CancellationToken.None))!.Id.Should().Be(id);
    }

    [Fact]
    public async Task Their_birth_is_what_they_declared()
    {
        (await Start(Ada)).ShouldSucceed();

        var tree = await application.Tree();
        var birth = tree.LifeEvents.Should().ContainSingle().Subject;
        birth.Kind.Should().Be("birth");
        birth.Date.Should().Be(new HistoricalDate("", "1990-03-14", "day"));
        birth.Certainty.Should().Be(GenealogyVocabulary.SelfDeclared);
        tree.Certainties.Should().ContainSingle(certainty => certainty.Code == GenealogyVocabulary.SelfDeclared);
        var place = tree.Places.Should().ContainSingle().Subject;
        place.Should().Be(new Place(birth.Location!.PlaceId!.Value, "Ville-Fictive", "commune", "Orne, France", "61999", 48.7, -0.5, "commune"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData(" ")]
    public async Task An_unknown_birth_surname_is_never_replaced_by_the_one_in_use(string? surnameAtBirth)
    {
        (await Start(Ada with { SurnameAtBirth = surnameAtBirth })).ShouldSucceed();

        var person = (await application.Tree()).People.Single();
        person.Name.Should().Be("Ada Exemple");
        person.Surname.Should().BeEmpty();
        person.OtherGivenNames.Should().Be("Marie Rose");
    }

    [Fact]
    public async Task Without_a_date_or_a_place_no_birth_is_recorded()
    {
        (await Start(Ada with { BirthDate = null, Birthplace = null })).ShouldSucceed();

        var tree = await application.Tree();
        tree.LifeEvents.Should().BeEmpty();
        tree.Certainties.Should().BeEmpty();
    }

    [Fact]
    public async Task A_place_outside_the_directory_is_kept_as_typed()
    {
        (await Start(Ada with { Birthplace = new Birthplace("Turin, Italie", null) })).ShouldSucceed();

        var tree = await application.Tree();
        tree.Places.Should().BeEmpty();
        tree.LifeEvents.Single().Location.Should().Be(new Location(null, "Turin, Italie"));
    }

    [Fact]
    public async Task A_place_already_recorded_is_used_again()
    {
        var recorded = (await application.Place(Ville.ToPlace(Guid.Empty))).ShouldSucceed();

        (await Start(Ada)).ShouldSucceed();

        (await application.Tree()).LifeEvents.Single().Location!.PlaceId.Should().Be(recorded);
    }

    [Fact]
    public async Task Everything_is_recorded_at_once_and_only_once()
    {
        (await Start(Ada)).ShouldSucceed();
        var written = application.Written.Count();

        (await Start(Ada)).ShouldFail().Should().Be(IdentificationErrors.TreeAlreadyStarted);

        application.Written.Should().HaveCount(written);
    }

    [Theory]
    [InlineData("2026-09-27")]
    [InlineData("1896-09-25")]
    public async Task A_birth_date_no_living_person_can_have_is_refused(string date)
    {
        (await Start(Ada with { BirthDate = DateOnly.Parse(date, CultureInfo.InvariantCulture) })).ShouldFail().Should().Be(IdentificationErrors.InvalidBirthDate);

        application.Written.Should().BeEmpty();
    }

    private Task<Result<Guid>> Start(StartTreeCommand command) =>
        new StartTree(application.Journal, application.Identifiers, application.Clock).Execute(command, CancellationToken.None);
}
