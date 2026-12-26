using FluentAssertions;
using Genealogie.Application.Accounts.CompleteRegistration;
using Genealogie.Application.Tests.Shared;
using Genealogie.Domain.Verifications;

namespace Genealogie.Application.Tests.Verifications;

public class OneTimeCodeVerificationTests
{
    private readonly TestApplication application = new();

    [Fact]
    public async Task A_verification_is_over_once_all_attempts_are_used()
    {
        var verification = await application.RequestAdaRegistration();
        for (var attempt = 0; attempt < OneTimeCodeChallenge.MaximumAttempts; attempt++)
        {
            await Complete(verification, TestApplication.WrongCode);
        }

        (await Complete(verification, TestApplication.SentCode)).ShouldFail().Should().Be(VerificationErrors.NotFound);
    }

    [Fact]
    public async Task The_right_code_still_works_after_a_few_wrong_ones()
    {
        var verification = await application.RequestAdaRegistration();
        await Complete(verification, TestApplication.WrongCode);

        (await Complete(verification, TestApplication.SentCode)).IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task An_expired_code_is_refused()
    {
        var verification = await application.RequestAdaRegistration();
        application.Clock.Now += OneTimeCodeChallenge.Lifetime;

        (await Complete(verification, TestApplication.SentCode)).ShouldFail().Should().Be(VerificationErrors.Expired);
    }

    private Task<Domain.Results.Result<Domain.Accounts.Account>> Complete(VerificationId verification, OneTimeCode code) =>
        application.CompleteRegistration.Execute(new CompleteRegistrationCommand(verification, code), CancellationToken.None);
}
