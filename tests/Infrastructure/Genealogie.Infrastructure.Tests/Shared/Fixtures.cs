using System.Security.Cryptography;
using Genealogie.Application.Common;
using Genealogie.Domain.Accounts;

namespace Genealogie.Infrastructure.Tests.Shared;

public sealed class FakeClock : IClock
{
    public DateTimeOffset Now { get; set; } = new(2026, 9, 26, 10, 0, 0, TimeSpan.Zero);
}

public static class Fixtures
{
    public static string NewKey() => Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));

    public static EmailAddress Email(string value) =>
        EmailAddress.Create(value).Match(email => email, error => throw new InvalidOperationException(error.Message));

    public static AccountRegistered Registration(string email = "ada@example.com") =>
        new(
            new AccountId(Guid.NewGuid()),
            Email(email),
            AccountName.Create("Ada").Match(name => name, error => throw new InvalidOperationException(error.Message)),
            new DateTimeOffset(2026, 9, 26, 10, 0, 0, TimeSpan.Zero));
}
