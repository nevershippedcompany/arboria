using FluentAssertions;
using Microsoft.Extensions.Options;
using Genealogie.Infrastructure.Accounts;
using Genealogie.Infrastructure.Tests.Shared;

namespace Genealogie.Infrastructure.Tests.Accounts;

public class HmacEmailAddressFingerprinterTests
{
    private static readonly string Key = Fixtures.NewKey();

    [Fact]
    public void The_same_address_always_gives_the_same_fingerprint()
    {
        Fingerprint("ada@example.com", Key).Should().Be(Fingerprint("ADA@example.com", Key));
    }

    [Fact]
    public void The_fingerprint_does_not_reveal_the_address()
    {
        Fingerprint("ada@example.com", Key).Should().NotContain("ada").And.MatchRegex("^[0-9a-f]{64}$");
    }

    [Fact]
    public void The_fingerprint_depends_on_the_secret_key()
    {
        Fingerprint("ada@example.com", Key).Should().NotBe(Fingerprint("ada@example.com", Fixtures.NewKey()));
    }

    private static string Fingerprint(string email, string key) =>
        new HmacEmailAddressFingerprinter(Options.Create(new EmailFingerprintOptions { Key = key })).Fingerprint(Fixtures.Email(email));
}
