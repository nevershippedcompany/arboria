using FluentAssertions;
using Genealogie.Domain.Genealogy;
using Genealogie.Domain.Tests.Shared;

namespace Genealogie.Domain.Tests.Genealogy;

public sealed class PersonNameTests
{
    private static readonly Person Unnamed = new(Guid.NewGuid(), "", "person", "historical");

    [Fact]
    public void The_name_shown_is_the_given_name_then_the_surname()
    {
        var person = (Unnamed with { Name = "Ancien nom", GivenName = " Ada ", OtherGivenNames = " Marie Rose ", Surname = "de Fictive " }).WithNameFromParts();

        person.Name.Should().Be("Ada de Fictive");
        person.OtherGivenNames.Should().Be("Marie Rose");
        person.CompleteName().Should().Be("Ada Marie Rose de Fictive");
    }

    [Theory]
    [InlineData("Ada", "", "Ada")]
    [InlineData("", "Fictive", "Fictive")]
    public void A_single_known_part_is_the_name_shown(string givenName, string surname, string expected) =>
        (Unnamed with { GivenName = givenName, Surname = surname }).WithNameFromParts().Name.Should().Be(expected);

    [Fact]
    public void Without_parts_the_name_stays_as_recorded() =>
        (Unnamed with { Name = "Foyer Fictif" }).WithNameFromParts().Name.Should().Be("Foyer Fictif");

    [Fact]
    public void A_person_without_a_name_nor_parts_is_refused() =>
        GenealogyState.CheckPerson(Unnamed.WithNameFromParts()).ShouldFail().Should().Be(GenealogyErrors.InvalidPerson);
}
