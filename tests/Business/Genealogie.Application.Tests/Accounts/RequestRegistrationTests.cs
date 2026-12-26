using FluentAssertions;
using Genealogie.Application.Accounts.RequestRegistration;
using Genealogie.Application.Tests.Shared;
using Genealogie.Domain.Accounts;

namespace Genealogie.Application.Tests.Accounts;

public class RequestRegistrationTests
{
    private readonly TestApplication application = new();

    [Fact]
    public async Task A_code_is_sent_to_the_email_address_to_register()
    {
        await application.RequestAdaRegistration();

        application.Sender.Sent.Should().Equal((TestApplication.AdaEmail, TestApplication.SentCode));
    }

    [Fact]
    public async Task No_account_is_opened_before_the_code_is_typed_back()
    {
        await application.RequestAdaRegistration();

        application.EventStore.Appended.Should().BeEmpty();
    }

    [Fact]
    public async Task An_email_address_already_registered_is_refused()
    {
        application.SeedRegistration(new AccountId(Guid.NewGuid()), TestApplication.AdaEmail);

        var result = await application.RequestRegistration.Execute(
            new RequestRegistrationCommand(TestApplication.AdaEmail, TestApplication.AdaName), CancellationToken.None);

        result.ShouldFail().Should().Be(AccountErrors.EmailAlreadyRegistered);
        application.Sender.Sent.Should().BeEmpty();
    }
}
