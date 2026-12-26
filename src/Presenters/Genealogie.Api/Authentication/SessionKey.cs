using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using Genealogie.Domain.Results;

namespace Genealogie.Api.Authentication;

/// <summary>
/// The secret an account holder keeps to renew their session without a new code. Only its fingerprint is stored, so
/// that reading the stored sessions never gives a way into one.
/// </summary>
public sealed record SessionKey
{
    private const char Separator = '.';
    private const int SecretSize = 32;

    private SessionKey(SessionId sessionId, string secret)
    {
        SessionId = sessionId;
        Secret = secret;
    }

    public SessionId SessionId { get; }

    private string Secret { get; }

    public string Value => $"{SessionId}{Separator}{Secret}";

    public string Fingerprint => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(Secret)));

    /// <returns>A new key of the session that cannot be guessed, even from its previous keys.</returns>
    public static SessionKey New(SessionId sessionId) =>
        new(sessionId, Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(SecretSize)));

    public static SessionKey Issue(SessionId sessionId, string secret) => new(sessionId, secret);

    // A key that cannot be read is refused like an ended session: there is nothing the holder can fix but log in again.
    public static Result<SessionKey> Create(string? candidate)
    {
        var parts = candidate?.Split(Separator) ?? [];

        return parts is [var id, { Length: > 0 } secret] && Guid.TryParse(id, out var sessionId)
            ? new SessionKey(new SessionId(sessionId), secret)
            : SessionErrors.Ended;
    }

    /// <remarks>Compared in constant time so that response timing reveals nothing about the expected key.</remarks>
    public bool Matches(string fingerprint) =>
        CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(Fingerprint), Encoding.ASCII.GetBytes(fingerprint));

    public override string ToString() => $"{SessionId}{Separator}***";
}
