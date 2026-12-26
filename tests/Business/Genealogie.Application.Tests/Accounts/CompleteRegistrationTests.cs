using FluentAssertions;
using Genealogie.Application.Accounts;
using Genealogie.Application.Accounts.CompleteRegistration;
using Genealogie.Application.Tests.Shared;
using Genealogie.Domain.Accounts;
using Genealogie.Domain.Verifications;

namespace Genealogie.Application.Tests.Accounts;

public class CompleteRegistrationTests
{
    private readonly TestApplication application = new();

    [Fact]
    public async Task The_sent_code_opens_the_account()
    {
        var verification = await application.RequestAdaRegistration();

        var account = (await Complete(verification, TestApplication.SentCode)).ShouldSucceed();

        account.Email.Should().Be(TestApplication.AdaEmail);
        account.Name.Should().Be(TestApplication.AdaName);
        application.EventStore.Appended.Select(tagged => tagged.Event).Should().Equal(
            new AccountRegistered(account.Id, TestApplication.AdaEmail, TestApplication.AdaName, application.Clock.Now));
    }

    [Fact]
    public async Task The_registration_is_tagged_with_the_account_and_the_email_fingerprint_only()
    {
        var account = await application.RegisterAda();

        application.EventStore.Appended.Single().Tags.Should().BeEquivalentTo(
        [
            AccountTags.Account(account.Id),
            AccountTags.EmailAddress(application.Fingerprinter.Fingerprint(TestApplication.AdaEmail)),
        ]);
    }

    [Fact]
    public async Task A_wrong_code_opens_no_account()
    {
        var verification = await application.RequestAdaRegistration();

        (await Complete(verification, TestApplication.WrongCode)).ShouldFail().Should().Be(VerificationErrors.WrongCode);
        application.EventStore.Appended.Should().BeEmpty();
    }

    [Fact]
    public async Task A_code_can_be_used_only_once()
    {
        var verification = await application.RequestAdaRegistration();
        await Complete(verification, TestApplication.SentCode);

        (await Complete(verification, TestApplication.SentCode)).ShouldFail().Should().Be(VerificationErrors.NotFound);
    }

    [Fact]
    public async Task An_unknown_verification_is_refused()
    {
        (await Complete(new VerificationId(Guid.NewGuid()), TestApplication.SentCode))
            .ShouldFail().Should().Be(VerificationErrors.NotFound);
    }

    [Fact]
    public async Task The_email_address_cannot_be_taken_twice_by_parallel_registrations()
    {
        var first = await application.RequestAdaRegistration();
        var second = await application.RequestAdaRegistration();
        await Complete(first, TestApplication.SentCode);

        (await Complete(second, TestApplication.SentCode)).ShouldFail().Should().Be(AccountErrors.EmailAlreadyRegistered);
        application.EventStore.Appended.Should().ContainSingle();
    }

    private Task<Domain.Results.Result<Account>> Complete(VerificationId verification, OneTimeCode code) =>
        application.CompleteRegistration.Execute(new CompleteRegistrationCommand(verification, code), CancellationToken.None);
}
