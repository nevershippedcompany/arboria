using FluentAssertions;
using Genealogie.Application.Sharing;
using Genealogie.Application.Sharing.CreateShareLink;
using Genealogie.Application.Sharing.ListShareLinks;
using Genealogie.Application.Sharing.OpenShareLink;
using Genealogie.Application.Sharing.RevokeShareLink;
using Genealogie.Application.Tests.Shared;
using Genealogie.Domain.Accounts;
using Genealogie.Domain.Results;
using Genealogie.Domain.Sharing;

namespace Genealogie.Application.Tests.Sharing;

public sealed class ShareLinkTests
{
    private static readonly AccountId Owner = new(Guid.Parse("a0000000-0000-0000-0000-000000000001"));

    private readonly InMemoryEventStore events = new();
    private readonly FakeClock clock = new();
    private readonly SequentialIdentifierGenerator identifiers = new();
    private readonly NumberedShareLinkSecrets secrets = new();

    [Fact]
    public async Task The_key_of_a_new_link_opens_it()
    {
        var created = await Create("Cousins");

        (await Open(created.Key)).ShouldSucceed().Should().Be(created.Link);
        created.Link.Label.Value.Should().Be("Cousins");
        created.Link.CreatedAt.Should().Be(clock.Now);
    }

    [Fact]
    public async Task A_link_is_recorded_without_its_secret()
    {
        var created = await Create("Cousins");

        events.Appended.Single().Event.Should().BeOfType<ShareLinkCreated>()
            .Which.SecretFingerprint.Should().NotBe(created.Key.Secret);
    }

    [Fact]
    public async Task The_secret_of_another_link_opens_nothing()
    {
        var first = await Create("Cousins");
        var second = await Create("Oncles");

        (await Open(first.Key with { Secret = second.Key.Secret })).ShouldFail().Should().Be(ShareLinkErrors.NotFound);
    }

    [Fact]
    public async Task A_revoked_link_opens_nothing_and_leaves_the_others_open()
    {
        var revoked = await Create("Cousins");
        var kept = await Create("Oncles");

        (await Revoke(revoked.Link.Id)).ShouldSucceed();

        (await Open(revoked.Key)).ShouldFail().Should().Be(ShareLinkErrors.NotFound);
        (await Open(kept.Key)).ShouldSucceed();
        (await new ListShareLinks(events).Execute(Owner, CancellationToken.None)).Should().Equal(kept.Link);
    }

    [Fact]
    public async Task An_unknown_or_already_revoked_link_cannot_be_revoked()
    {
        var created = await Create("Cousins");
        (await Revoke(created.Link.Id)).ShouldSucceed();

        (await Revoke(created.Link.Id)).ShouldFail().Should().Be(ShareLinkErrors.NotFound);
        (await Revoke(new ShareLinkId(Guid.Empty))).ShouldFail().Should().Be(ShareLinkErrors.NotFound);
    }

    [Fact]
    public async Task Someone_else_neither_lists_nor_revokes_a_link()
    {
        var stranger = new AccountId(Guid.Parse("a0000000-0000-0000-0000-000000000002"));
        var created = await Create("Cousins");

        (await new ListShareLinks(events).Execute(stranger, CancellationToken.None)).Should().BeEmpty();
        (await new RevokeShareLink(events, clock).Execute(new RevokeShareLinkCommand(stranger, created.Link.Id), CancellationToken.None))
            .ShouldFail().Should().Be(ShareLinkErrors.NotFound);
        (await Open(created.Key)).ShouldSucceed().Owner.Should().Be(Owner);
    }

    private async Task<CreatedShareLink> Create(string label) =>
        (await new CreateShareLink(events, secrets, identifiers, clock).Execute(
            new CreateShareLinkCommand(Owner, ShareLinkLabel.Create(label).ShouldSucceed()), CancellationToken.None)).ShouldSucceed();

    private Task<Result> Revoke(ShareLinkId id) =>
        new RevokeShareLink(events, clock).Execute(new RevokeShareLinkCommand(Owner, id), CancellationToken.None);

    private Task<Result<ShareLink>> Open(ShareLinkKey key) =>
        new OpenShareLink(events, secrets).Execute(new OpenShareLinkQuery(key), CancellationToken.None);

    private sealed class NumberedShareLinkSecrets : IShareLinkSecrets
    {
        private int next;

        public string Generate() => $"secret-{++next}";

        public string Fingerprint(string secret) => new([.. secret.Reverse()]);

        public bool Matches(string secret, string fingerprint) => Fingerprint(secret) == fingerprint;
    }
}
