using FluentAssertions;
using Genealogie.Domain.Tests.Shared;
using Genealogie.Domain.Verifications;

namespace Genealogie.Domain.Tests.Verifications;

public class OneTimeCodeTests
{
    [Fact]
    public void A_code_is_made_of_six_digits()
    {
        OneTimeCode.Create(" 012345 ").ShouldSucceed().Value.Should().Be("012345");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("12345")]
    [InlineData("1234567")]
    [InlineData("12a456")]
    public void Anything_else_is_rejected(string? candidate)
    {
        OneTimeCode.Create(candidate).ShouldFail().Should().Be(VerificationErrors.InvalidCodeFormat);
    }
}
