using FluentAssertions;
using Genealogie.Domain.Sharing;
using Genealogie.Domain.Tests.Shared;

namespace Genealogie.Domain.Tests.Sharing;

public sealed class ShareLinkKeyTests
{
    private static readonly ShareLinkKey Key = new(new ShareLinkId(Guid.Parse("10000000-0000-0000-0000-000000000001")), "secret");

    [Fact]
    public void A_key_reads_back_from_what_the_link_carries() =>
        ShareLinkKey.Create(Key.Value).ShouldSucceed().Should().Be(Key);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("10000000-0000-0000-0000-000000000001")]
    [InlineData("10000000-0000-0000-0000-000000000001.")]
    [InlineData("not-an-id.secret")]
    [InlineData("10000000-0000-0000-0000-000000000001.secret.more")]
    public void A_key_that_cannot_be_read_is_refused_like_an_unknown_link(string? candidate) =>
        ShareLinkKey.Create(candidate).ShouldFail().Should().Be(ShareLinkErrors.NotFound);

    [Fact]
    public void A_printed_key_does_not_show_its_secret() => Key.ToString().Should().NotContain("secret");
}
