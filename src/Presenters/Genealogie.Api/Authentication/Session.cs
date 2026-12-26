using Genealogie.Domain.Accounts;
using Genealogie.Domain.Results;

namespace Genealogie.Api.Authentication;

/// <summary>
/// Keeps an account holder logged in to the API between the short-lived access tokens. Each renewal swaps the key for
/// a new one, so a copied key stops working as soon as its holder renews; a session left unused for too long ends.
/// </summary>
/// <remarks>
/// Only the fingerprint of the key is kept, so that whoever reads the stored sessions cannot use them. A session opened
/// through OAuth is for one resource, such as the MCP server, and is only ever renewed for it; any other is for the API.
/// </remarks>
public sealed record Session(SessionId Id, AccountId AccountId, string KeyFingerprint, DateTimeOffset LastUsedAt, Maybe<string> Resource)
{
    public static readonly TimeSpan IdleLifetime = TimeSpan.FromDays(30);

    public DateTimeOffset ExpiresAt => LastUsedAt + IdleLifetime;

    public static Session Open(AccountId accountId, SessionKey key, DateTimeOffset openedAt, Maybe<string> resource) =>
        new(key.SessionId, accountId, key.Fingerprint, openedAt, resource);

    public bool HasEnded(DateTimeOffset at) => at >= ExpiresAt;

    /// <summary>Renews the session for the resource it was opened for, and never for another one.</summary>
    public Result<Session> Renew(SessionKey presented, Maybe<string> resource, SessionKey next, DateTimeOffset renewedAt) =>
        (resource.Equals(Resource) ? EnsureUsableWith(presented, renewedAt) : SessionErrors.Ended)
            .Map(() => this with { KeyFingerprint = next.Fingerprint, LastUsedAt = renewedAt });

    /// <summary>Checks that the key may log out of the session, which is then forgotten.</summary>
    public Result Close(SessionKey presented, DateTimeOffset closedAt) => EnsureUsableWith(presented, closedAt);

    // Why a session is refused is not told apart, so that a guessed or stolen key learns nothing.
    private Result EnsureUsableWith(SessionKey presented, DateTimeOffset at) =>
        !HasEnded(at) && presented.Matches(KeyFingerprint) ? Result.Ok() : SessionErrors.Ended;
}
