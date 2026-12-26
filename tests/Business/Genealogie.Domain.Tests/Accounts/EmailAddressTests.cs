using FluentAssertions;
using Genealogie.Domain.Accounts;
using Genealogie.Domain.Tests.Shared;

namespace Genealogie.Domain.Tests.Accounts;

public class EmailAddressTests
{
    [Fact]
    public void Two_spellings_of_the_same_address_are_equal()
    {
        EmailAddress.Create("  Ada@Example.COM ").ShouldSucceed()
            .Should().Be(EmailAddress.Create("ada@example.com").ShouldSucceed());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("ada")]
    [InlineData("ada@example")]
    [InlineData("ada lovelace@example.com")]
    public void An_address_without_a_valid_shape_is_rejected(string? candidate)
    {
        EmailAddress.Create(candidate).ShouldFail().Should().Be(AccountErrors.InvalidEmailAddress);
    }

    [Fact]
    public void An_address_longer_than_254_characters_is_rejected()
    {
        EmailAddress.Create($"{new string('a', 245)}@example.com").ShouldFail().Should().Be(AccountErrors.InvalidEmailAddress);
    }
}
