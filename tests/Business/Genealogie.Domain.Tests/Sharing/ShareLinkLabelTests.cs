using FluentAssertions;
using Genealogie.Domain.Sharing;
using Genealogie.Domain.Tests.Shared;

namespace Genealogie.Domain.Tests.Sharing;

public sealed class ShareLinkLabelTests
{
    [Fact]
    public void A_label_is_kept_without_the_spaces_around_it() =>
        ShareLinkLabel.Create("  Cousins ").ShouldSucceed().Value.Should().Be("Cousins");

    [Fact]
    public void A_missing_or_too_long_label_is_refused()
    {
        foreach (var candidate in new[] { null, " ", new string('a', 101) })
        {
            ShareLinkLabel.Create(candidate).ShouldFail().Should().Be(ShareLinkErrors.InvalidLabel);
        }
    }
}
