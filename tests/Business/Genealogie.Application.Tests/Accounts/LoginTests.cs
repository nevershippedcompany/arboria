using FluentAssertions;
using Genealogie.Application.Accounts.CompleteLogin;
using Genealogie.Application.Accounts.RequestLogin;
using Genealogie.Application.Tests.Shared;
using Genealogie.Domain.Accounts;
using Genealogie.Domain.Verifications;

namespace Genealogie.Application.Tests.Accounts;

public class LoginTests
{
    private readonly TestApplication application = new();

    [Fact]
    public async Task A_code_is_sent_to_the_account_email_address()
    {
        await application.RegisterAda();
        application.Sender.Sent.Clear();

        (await RequestLogin(TestApplication.AdaEmail)).ShouldSucceed();

        application.Sender.Sent.Should().Equal((TestApplication.AdaEmail, TestApplication.SentCode));
    }

    [Fact]
    public async Task An_email_address_without_account_is_refused()
    {
        (await RequestLogin(TestApplication.AdaEmail)).ShouldFail().Should().Be(AccountErrors.NotFound);
        application.Sender.Sent.Should().BeEmpty();
    }

    [Fact]
    public async Task The_sent_code_logs_the_account_holder_in()
    {
        var account = await application.RegisterAda();
        var verification = (await RequestLogin(TestApplication.AdaEmail)).ShouldSucceed();

        (await CompleteLogin(verification, TestApplication.SentCode)).ShouldSucceed().Should().Be(account);
    }

    [Fact]
    public async Task A_wrong_code_does_not_log_in()
    {
        await application.RegisterAda();
        var verification = (await RequestLogin(TestApplication.AdaEmail)).ShouldSucceed();

        (await CompleteLogin(verification, TestApplication.WrongCode)).ShouldFail().Should().Be(VerificationErrors.WrongCode);
    }

    [Fact]
    public async Task A_registration_code_cannot_be_used_to_log_in()
    {
        var registration = await application.RequestAdaRegistration();

        (await CompleteLogin(registration, TestApplication.SentCode)).ShouldFail().Should().Be(VerificationErrors.NotFound);
    }

    private Task<Domain.Results.Result<VerificationId>> RequestLogin(EmailAddress email) =>
        application.RequestLogin.Execute(new RequestLoginCommand(email), CancellationToken.None);

    private Task<Domain.Results.Result<Account>> CompleteLogin(VerificationId verification, OneTimeCode code) =>
        application.CompleteLogin.Execute(new CompleteLoginCommand(verification, code), CancellationToken.None);
}
