using FluentAssertions;
using Genealogie.Application.Accounts.GetAccount;
using Genealogie.Application.Tests.Shared;
using Genealogie.Domain.Accounts;

namespace Genealogie.Application.Tests.Accounts;

public class GetAccountTests
{
    private readonly TestApplication application = new();

    [Fact]
    public async Task A_registered_account_is_found()
    {
        var account = await application.RegisterAda();

        (await application.GetAccount.Execute(new GetAccountQuery(account.Id), CancellationToken.None))
            .ShouldSucceed().Should().Be(account);
    }

    [Fact]
    public async Task An_unknown_account_is_not_found()
    {
        (await application.GetAccount.Execute(new GetAccountQuery(new AccountId(Guid.NewGuid())), CancellationToken.None))
            .ShouldFail().Should().Be(AccountErrors.NotFound);
    }
}
