using FluentAssertions;
using Genealogie.Domain.Tests.Shared;
using Genealogie.Domain.Verifications;

namespace Genealogie.Domain.Tests.Verifications;

public class OneTimeCodeChallengeTests
{
    private static readonly DateTimeOffset IssuedAt = new(2026, 9, 26, 10, 0, 0, TimeSpan.Zero);
    private static readonly OneTimeCode Code = OneTimeCode.Create("123456").ShouldSucceed();
    private static readonly OneTimeCode OtherCode = OneTimeCode.Create("654321").ShouldSucceed();

    [Fact]
    public void The_expected_code_is_accepted()
    {
        OneTimeCodeChallenge.Issue(Code, IssuedAt).Attempt(Code, IssuedAt.AddMinutes(1)).ShouldSucceed();
    }

    [Fact]
    public void The_same_code_can_only_be_accepted_once()
    {
        var challenge = OneTimeCodeChallenge.Issue(Code, IssuedAt);

        challenge.Attempt(Code, IssuedAt).ShouldSucceed();

        challenge.Attempt(Code, IssuedAt).ShouldFail();
        challenge.IsSpent(IssuedAt).Should().BeTrue();
    }

    [Fact]
    public void Another_code_is_refused_and_consumes_an_attempt()
    {
        var challenge = OneTimeCodeChallenge.Issue(Code, IssuedAt);

        challenge.Attempt(OtherCode, IssuedAt).ShouldFail().Should().Be(VerificationErrors.WrongCode);
        challenge.RemainingAttempts.Should().Be(OneTimeCodeChallenge.MaximumAttempts - 1);
    }

    [Fact]
    public void A_code_is_refused_once_the_challenge_has_expired()
    {
        var challenge = OneTimeCodeChallenge.Issue(Code, IssuedAt);

        challenge.Attempt(Code, IssuedAt + OneTimeCodeChallenge.Lifetime).ShouldFail().Should().Be(VerificationErrors.Expired);
    }

    [Fact]
    public void Even_the_expected_code_is_refused_after_too_many_attempts()
    {
        var challenge = OneTimeCodeChallenge.Issue(Code, IssuedAt);
        for (var attempt = 0; attempt < OneTimeCodeChallenge.MaximumAttempts; attempt++)
        {
            challenge.Attempt(OtherCode, IssuedAt);
        }

        challenge.Attempt(Code, IssuedAt).ShouldFail().Should().Be(VerificationErrors.TooManyAttempts);
        challenge.IsSpent(IssuedAt).Should().BeTrue();
    }

    [Fact]
    public void A_fresh_challenge_is_not_spent()
    {
        OneTimeCodeChallenge.Issue(Code, IssuedAt).IsSpent(IssuedAt).Should().BeFalse();
    }
}
