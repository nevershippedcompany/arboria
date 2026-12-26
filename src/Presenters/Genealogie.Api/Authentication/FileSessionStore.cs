using System.Text.Json;
using Microsoft.Extensions.Options;
using Genealogie.Application.Common;
using Genealogie.Domain.Accounts;
using Genealogie.Domain.Results;

namespace Genealogie.Api.Authentication;

/// <summary>
/// Keeps the open sessions in a JSON file readable by its owner only, loaded in memory on first use. Ended sessions
/// are dropped whenever the file is written, so it only ever holds the live ones. It serialises every access, so it
/// suits a single instance of the application.
/// </summary>
/// <remarks>
/// Sessions change at every renewal and are forgotten once ended: they are not business facts, and are kept apart
/// from the event store.
/// </remarks>
public sealed class FileSessionStore(IOptions<FileSessionStoreOptions> options, IClock clock) : IDisposable
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly string filePath = options.Value.FilePath;
    private readonly SemaphoreSlim gate = new(1, 1);
    private Dictionary<Guid, StoredSession>? sessions;

    public Task Add(Session session, CancellationToken cancellationToken) =>
        Change(all => all[session.Id.Value] = StoredSession.From(session), cancellationToken);

    /// <returns>The session, unless it is unknown or has ended.</returns>
    public async Task<Maybe<Session>> Find(SessionId id, CancellationToken cancellationToken)
    {
        await gate.WaitAsync(cancellationToken);
        try
        {
            return (await Sessions(cancellationToken)).TryGetValue(id.Value, out var stored) && !stored.ToSession().HasEnded(clock.Now)
                ? Maybe<Session>.Some(stored.ToSession())
                : Maybe<Session>.None;
        }
        finally
        {
            gate.Release();
        }
    }

    /// <summary>
    /// Replaces the session only if it is still as it was read, so that a key presented twice at the same time renews
    /// the session only once.
    /// </summary>
    /// <returns>Whether the session was replaced.</returns>
    public async Task<bool> Replace(Session current, Session renewed, CancellationToken cancellationToken)
    {
        var replaced = false;
        await Change(
            all =>
            {
                if (all.TryGetValue(current.Id.Value, out var stored) && stored.ToSession() == current)
                {
                    all[current.Id.Value] = StoredSession.From(renewed);
                    replaced = true;
                }
            },
            cancellationToken);
        return replaced;
    }

    public Task Remove(SessionId id, CancellationToken cancellationToken) =>
        Change(all => all.Remove(id.Value), cancellationToken);

    public void Dispose() => gate.Dispose();

    private async Task Change(Action<Dictionary<Guid, StoredSession>> change, CancellationToken cancellationToken)
    {
        await gate.WaitAsync(cancellationToken);
        try
        {
            var all = await Sessions(cancellationToken);
            change(all);
            foreach (var ended in all.Where(pair => pair.Value.ToSession().HasEnded(clock.Now)).Select(pair => pair.Key).ToList())
            {
                all.Remove(ended);
            }

            await Write(all, cancellationToken);
        }
        finally
        {
            gate.Release();
        }
    }

    private async Task<Dictionary<Guid, StoredSession>> Sessions(CancellationToken cancellationToken)
    {
        if (sessions is null)
        {
            var stored = File.Exists(filePath)
                ? JsonSerializer.Deserialize<List<StoredSession>>(await File.ReadAllTextAsync(filePath, cancellationToken), Json) ?? []
                : [];
            sessions = stored.ToDictionary(session => session.SessionId);
        }

        return sessions;
    }

    // Written aside then moved over the file, so that a crash while writing never loses every session.
    private async Task Write(Dictionary<Guid, StoredSession> all, CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(filePath))!);
        var pending = $"{filePath}.pending";
        await File.WriteAllTextAsync(pending, JsonSerializer.Serialize(all.Values, Json), cancellationToken);
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(pending, UnixFileMode.UserRead | UnixFileMode.UserWrite);
        }

        File.Move(pending, filePath, overwrite: true);
    }

    // A session stored before sessions had a resource is one of the API itself.
    private sealed record StoredSession(Guid SessionId, Guid AccountId, string KeyFingerprint, DateTimeOffset LastUsedAt, string? Resource)
    {
        public static StoredSession From(Session session) =>
            new(session.Id.Value, session.AccountId.Value, session.KeyFingerprint, session.LastUsedAt, session.Resource.Match<string?>(resource => resource, () => null));

        public Session ToSession() =>
            new(new SessionId(SessionId), new AccountId(AccountId), KeyFingerprint, LastUsedAt, Resource is null ? Maybe<string>.None : Maybe<string>.Some(Resource));
    }
}
