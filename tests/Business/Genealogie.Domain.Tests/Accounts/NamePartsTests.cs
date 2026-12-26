using FluentAssertions;
using Genealogie.Domain.Accounts;
using Genealogie.Domain.Results;

namespace Genealogie.Domain.Tests.Accounts;

public sealed class NamePartsTests
{
    [Fact]
    public void A_name_is_trimmed_and_shown_given_name_first() =>
        NameParts.Create(" Ada ", " de Fictive ").Match(name => name.ToString(), error => error.Code).Should().Be("Ada de Fictive");

    [Theory]
    [InlineData("", "Fictive")]
    [InlineData("Ada", " ")]
    [InlineData(null, null)]
    public void Both_parts_are_required(string? givenName, string? surname) =>
        Refusal(givenName, surname).Should().Be(AccountErrors.InvalidName);

    [Fact]
    public void The_whole_name_has_the_length_of_an_account_name()
    {
        Refusal(new string('a', 50), new string('b', 50)).Should().Be(AccountErrors.InvalidName);
        NameParts.Create(new string('a', 50), new string('b', 49)).IsSuccess.Should().BeTrue();
    }

    private static Error Refusal(string? givenName, string? surname) => NameParts.Create(givenName, surname).Error;
}
