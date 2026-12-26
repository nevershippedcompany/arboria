using FluentAssertions;
using Genealogie.Infrastructure.Verifications;

namespace Genealogie.Infrastructure.Tests.Verifications;

public class RandomOneTimeCodeGeneratorTests
{
    [Fact]
    public void Codes_are_six_digits_and_vary()
    {
        var generator = new RandomOneTimeCodeGenerator();

        var codes = Enumerable.Range(0, 50).Select(_ => generator.Generate().Value).ToList();

        codes.Should().AllSatisfy(code => code.Should().MatchRegex("^[0-9]{6}$"));
        codes.Distinct().Should().HaveCountGreaterThan(1);
    }
}
