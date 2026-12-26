using FluentAssertions;
using Genealogie.Infrastructure.Sharing;

namespace Genealogie.Infrastructure.Tests.Sharing;

public sealed class RandomShareLinkSecretsTests
{
    private readonly RandomShareLinkSecrets secrets = new();

    [Fact]
    public void A_secret_is_long_new_each_time_and_fits_in_an_address()
    {
        var secret = secrets.Generate();

        secret.Should().MatchRegex("^[A-Za-z0-9_-]{43}$").And.NotBe(secrets.Generate());
    }

    [Fact]
    public void A_fingerprint_recognises_its_secret_only()
    {
        var secret = secrets.Generate();
        var fingerprint = secrets.Fingerprint(secret);

        fingerprint.Should().NotContain(secret);
        secrets.Matches(secret, fingerprint).Should().BeTrue();
        secrets.Matches(secrets.Generate(), fingerprint).Should().BeFalse();
    }
}
