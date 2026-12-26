using FluentAssertions;
using Genealogie.Domain.Accounts;
using Genealogie.Domain.Tests.Shared;

namespace Genealogie.Domain.Tests.Accounts;

public class AccountNameTests
{
    [Fact]
    public void A_name_is_kept_without_surrounding_spaces()
    {
        AccountName.Create("  Ada Lovelace ").ShouldSucceed().Value.Should().Be("Ada Lovelace");
    }

    [Fact]
    public void A_name_given_in_its_parts_keeps_them()
    {
        var name = AccountName.Create(" Ada ", "de Fictive").ShouldSucceed();

        name.Value.Should().Be("Ada de Fictive");
        name.Parts.Should().Be(NameParts.Create("Ada", "de Fictive").ShouldSucceed());
    }

    [Fact]
    public void A_whole_name_is_never_split()
    {
        AccountName.Create("Ada de Fictive").ShouldSucceed().Parts.Should().BeNull();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void A_name_is_required(string? candidate)
    {
        AccountName.Create(candidate).ShouldFail().Should().Be(AccountErrors.InvalidName);
    }

    [Fact]
    public void A_name_longer_than_100_characters_is_rejected()
    {
        AccountName.Create(new string('a', 101)).ShouldFail().Should().Be(AccountErrors.InvalidName);
    }
}
