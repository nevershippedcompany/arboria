using FluentAssertions;
using Genealogie.Api.Authentication;
using Genealogie.Api.Tests.Shared;

namespace Genealogie.Api.Tests.Authentication;

public class SessionKeyTests
{
    private static readonly SessionKey Key = SessionKey.Issue(new SessionId(Guid.NewGuid()), "secret");

    [Fact]
    public void A_key_is_read_back_from_its_value()
    {
        SessionKey.Create(Key.Value).ShouldSucceed().Should().Be(Key);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not-a-session.secret")]
    [InlineData("0f8fad5b-d9cb-469f-a165-70867728950e.")]
    [InlineData("0f8fad5b-d9cb-469f-a165-70867728950e")]
    public void A_malformed_key_is_refused_as_an_ended_session(string? candidate)
    {
        SessionKey.Create(candidate).ShouldFail().Should().Be(SessionErrors.Ended);
    }

    [Fact]
    public void New_keys_of_a_session_never_repeat()
    {
        var session = new SessionId(Guid.NewGuid());

        var keys = Enumerable.Range(0, 50).Select(_ => SessionKey.New(session)).ToList();

        keys.Should().AllSatisfy(key => key.SessionId.Should().Be(session));
        keys.Select(key => key.Fingerprint).Should().OnlyHaveUniqueItems();
        SessionKey.Create(keys[0].Value).ShouldSucceed().Should().Be(keys[0]);
    }

    [Fact]
    public void The_secret_never_shows_when_the_key_is_written_out()
    {
        Key.ToString().Should().NotContain("secret");
    }
}
