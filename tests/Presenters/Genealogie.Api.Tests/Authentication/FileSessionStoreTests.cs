using FluentAssertions;
using Microsoft.Extensions.Options;
using Genealogie.Api.Authentication;
using Genealogie.Api.Tests.Shared;
using Genealogie.Domain.Accounts;
using Genealogie.Domain.Results;

namespace Genealogie.Api.Tests.Authentication;

public sealed class FileSessionStoreTests : IDisposable
{
    private readonly TemporaryDirectory directory = new();
    private readonly FakeClock clock = new();
    private readonly SessionKey key = SessionKey.Issue(new SessionId(Guid.NewGuid()), "a-secret-kept-by-its-holder");
    private readonly Session session;

    public FileSessionStoreTests() => session = Session.Open(new AccountId(Guid.NewGuid()), key, clock.Now, Maybe<string>.None);

    public void Dispose() => directory.Dispose();

    [Fact]
    public async Task A_session_is_found_after_a_restart_without_its_key_in_clear()
    {
        using (var store = NewStore())
        {
            await store.Add(session, CancellationToken.None);
        }

        using var restarted = NewStore();

        (await Find(restarted, session.Id)).Should().Be(session);
        (await File.ReadAllTextAsync(directory.File("sessions.json"))).Should().NotContain("a-secret-kept-by-its-holder");
    }

    [Fact]
    public async Task The_resource_of_a_session_is_kept()
    {
        var forTheMcpServer = session with { Resource = Maybe<string>.Some("https://genealogie.example.com/mcp") };
        using (var store = NewStore())
        {
            await store.Add(forTheMcpServer, CancellationToken.None);
        }

        using var restarted = NewStore();

        (await Find(restarted, session.Id)).Should().Be(forTheMcpServer);
    }

    [Fact]
    public async Task A_session_kept_before_sessions_had_a_resource_is_one_of_the_api()
    {
        await File.WriteAllTextAsync(
            directory.File("sessions.json"),
            $$"""[{"sessionId":"{{session.Id}}","accountId":"{{session.AccountId.Value}}","keyFingerprint":"{{key.Fingerprint}}","lastUsedAt":"{{clock.Now:O}}"}]""");
        using var store = NewStore();

        (await Find(store, session.Id)).Should().Be(session);
    }

    [Fact]
    public async Task The_file_is_readable_by_its_owner_only()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        using var store = NewStore();
        await store.Add(session, CancellationToken.None);

        File.GetUnixFileMode(directory.File("sessions.json")).Should().Be(UnixFileMode.UserRead | UnixFileMode.UserWrite);
    }

    [Fact]
    public async Task A_session_is_replaced_by_its_renewal()
    {
        using var store = NewStore();
        await store.Add(session, CancellationToken.None);
        var renewed = session with { KeyFingerprint = "next", LastUsedAt = clock.Now.AddHours(1) };

        (await store.Replace(session, renewed, CancellationToken.None)).Should().BeTrue();

        (await Find(store, session.Id)).Should().Be(renewed);
    }

    [Fact]
    public async Task A_session_already_renewed_is_not_replaced_again()
    {
        using var store = NewStore();
        await store.Add(session, CancellationToken.None);
        var first = session with { KeyFingerprint = "first renewal" };
        await store.Replace(session, first, CancellationToken.None);

        (await store.Replace(session, session with { KeyFingerprint = "second renewal" }, CancellationToken.None)).Should().BeFalse();

        (await Find(store, session.Id)).Should().Be(first);
    }

    [Fact]
    public async Task A_removed_session_is_no_longer_found()
    {
        using (var store = NewStore())
        {
            await store.Add(session, CancellationToken.None);
            await store.Remove(session.Id, CancellationToken.None);
        }

        using var restarted = NewStore();

        (await restarted.Find(session.Id, CancellationToken.None)).HasValue.Should().BeFalse();
    }

    [Fact]
    public async Task An_ended_session_is_not_found_and_leaves_the_file_at_the_next_change()
    {
        using var store = NewStore();
        await store.Add(session, CancellationToken.None);
        clock.Now += Session.IdleLifetime;

        (await store.Find(session.Id, CancellationToken.None)).HasValue.Should().BeFalse();
        await store.Add(Session.Open(session.AccountId, SessionKey.Issue(new SessionId(Guid.NewGuid()), "other"), clock.Now, Maybe<string>.None), CancellationToken.None);

        (await File.ReadAllTextAsync(directory.File("sessions.json"))).Should().NotContain(session.Id.ToString());
    }

    private FileSessionStore NewStore() =>
        new(Options.Create(new FileSessionStoreOptions { FilePath = directory.File("sessions.json") }), clock);

    private static async Task<Session> Find(FileSessionStore store, SessionId id) =>
        (await store.Find(id, CancellationToken.None)).Match(found => found, () => throw new Xunit.Sdk.XunitException("The session was not found."));
}
