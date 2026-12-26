using FluentAssertions;
using Genealogie.Domain.Accounts;
using Genealogie.Domain.Tests.Shared;

namespace Genealogie.Domain.Tests.Accounts;

public class AccountRegistrationTests
{
    private static readonly AccountId Id = new(Guid.NewGuid());
    private static readonly EmailAddress Email = EmailAddress.Create("ada@example.com").ShouldSucceed();
    private static readonly AccountName Name = AccountName.Create("Ada").ShouldSucceed();
    private static readonly DateTimeOffset Now = new(2026, 9, 26, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public void An_unused_email_address_opens_an_account()
    {
        var registered = AccountRegistration.Register([], Id, Email, Name, Now).ShouldSucceed();

        registered.Should().Be(new AccountRegistered(Id, Email, Name, Now));
    }

    [Fact]
    public void An_email_address_opens_at_most_one_account()
    {
        IDomainEvent[] history = [new AccountRegistered(new AccountId(Guid.NewGuid()), Email, Name, Now.AddDays(-1))];

        AccountRegistration.Register(history, Id, Email, Name, Now).ShouldFail().Should().Be(AccountErrors.EmailAlreadyRegistered);
    }
}
