using FluentAssertions;
using Genealogie.Api.Authentication;
using Genealogie.Api.Tests.Shared;
using Genealogie.Domain.Accounts;
using Genealogie.Domain.Results;

namespace Genealogie.Api.Tests.Authentication;

public class SessionTests
{
    private static readonly DateTimeOffset OpenedAt = new(2026, 9, 26, 10, 0, 0, TimeSpan.Zero);
    private static readonly SessionId Id = new(Guid.NewGuid());
    private static readonly SessionKey FirstKey = SessionKey.Issue(Id, "first");
    private static readonly SessionKey SecondKey = SessionKey.Issue(Id, "second");
    private static readonly SessionKey ThirdKey = SessionKey.Issue(Id, "third");

    private static readonly Maybe<string> TheApi = Maybe<string>.None;
    private static readonly Maybe<string> McpServer = Maybe<string>.Some("https://genealogie.example.com/mcp");

    private readonly Session session = Session.Open(new AccountId(Guid.NewGuid()), FirstKey, OpenedAt, TheApi);

    [Fact]
    public void Its_key_renews_the_session_for_a_next_key()
    {
        var renewed = session.Renew(FirstKey, TheApi, SecondKey, OpenedAt.AddHours(1)).ShouldSucceed();

        renewed.Should().Be(session with { KeyFingerprint = SecondKey.Fingerprint, LastUsedAt = OpenedAt.AddHours(1) });
    }

    [Fact]
    public void A_key_already_swapped_for_a_next_one_is_refused()
    {
        var renewed = session.Renew(FirstKey, TheApi, SecondKey, OpenedAt).ShouldSucceed();

        renewed.Renew(FirstKey, TheApi, ThirdKey, OpenedAt).ShouldFail().Should().Be(SessionErrors.Ended);
        renewed.Renew(SecondKey, TheApi, ThirdKey, OpenedAt).ShouldSucceed();
    }

    [Fact]
    public void A_session_left_unused_too_long_has_ended()
    {
        var end = OpenedAt + Session.IdleLifetime;

        session.HasEnded(end).Should().BeTrue();
        session.Renew(FirstKey, TheApi, SecondKey, end).ShouldFail().Should().Be(SessionErrors.Ended);
    }

    [Fact]
    public void Each_renewal_keeps_the_session_alive_for_another_idle_lifetime()
    {
        var renewedAt = OpenedAt + Session.IdleLifetime - TimeSpan.FromMinutes(1);
        var renewed = session.Renew(FirstKey, TheApi, SecondKey, renewedAt).ShouldSucceed();

        renewed.ExpiresAt.Should().Be(renewedAt + Session.IdleLifetime);
        renewed.HasEnded(OpenedAt + Session.IdleLifetime).Should().BeFalse();
    }

    [Fact]
    public void A_session_is_renewed_only_for_the_resource_it_was_opened_for()
    {
        var forTheMcpServer = Session.Open(new AccountId(Guid.NewGuid()), FirstKey, OpenedAt, McpServer);

        forTheMcpServer.Renew(FirstKey, TheApi, SecondKey, OpenedAt).ShouldFail().Should().Be(SessionErrors.Ended);
        session.Renew(FirstKey, McpServer, SecondKey, OpenedAt).ShouldFail().Should().Be(SessionErrors.Ended);
        forTheMcpServer.Renew(FirstKey, McpServer, SecondKey, OpenedAt).ShouldSucceed();
    }

    [Fact]
    public void Its_key_closes_the_session()
    {
        session.Close(FirstKey, OpenedAt).ShouldSucceed();
    }

    [Fact]
    public void Another_key_cannot_close_the_session()
    {
        session.Close(SecondKey, OpenedAt).ShouldFail().Should().Be(SessionErrors.Ended);
    }

    [Fact]
    public void The_session_keeps_only_the_fingerprint_of_its_key()
    {
        session.KeyFingerprint.Should().Be(FirstKey.Fingerprint).And.NotContain("first");
    }
}
