using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Caching.Memory;
using Genealogie.Domain.Accounts;
using Genealogie.Domain.Results;

namespace Genealogie.Api.OAuth;

/// <summary>What the holder agreed to, waiting for the client that asked to exchange its code for tokens.</summary>
public sealed record AuthorizationGrant(AccountId AccountId, string ClientId, string RedirectUri, string CodeChallenge)
{
    /// <summary>
    /// Checks that the code is redeemed by the client it was issued to, and with the verifier of its challenge (PKCE),
    /// so that a code caught on its way back to the client is worth nothing.
    /// </summary>
    public bool IsRedeemableBy(string? clientId, string? redirectUri, string? codeVerifier) =>
        clientId == ClientId
        && redirectUri == RedirectUri
        && codeVerifier is not null
        && CryptographicOperations.FixedTimeEquals(
            Encoding.ASCII.GetBytes(Base64Url.EncodeToString(SHA256.HashData(Encoding.ASCII.GetBytes(codeVerifier)))),
            Encoding.ASCII.GetBytes(CodeChallenge));
}

/// <summary>
/// The authorization codes given to clients, each redeemable once and for a few minutes. They are kept in memory, like
/// the pending verifications: a code lost with a restart only means authorizing again.
/// </summary>
public sealed class AuthorizationCodes(IMemoryCache cache)
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(5);

    private const int CodeSize = 32;

    private readonly Lock gate = new();

    public string Issue(AuthorizationGrant grant)
    {
        var code = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(CodeSize));
        cache.Set(Key(code), grant, Lifetime);
        return code;
    }

    /// <returns>The grant of the code, which can never be redeemed again.</returns>
    public Maybe<AuthorizationGrant> Redeem(string? code)
    {
        lock (gate)
        {
            if (code is null || !cache.TryGetValue(Key(code), out AuthorizationGrant? grant))
            {
                return Maybe<AuthorizationGrant>.None;
            }

            cache.Remove(Key(code));
            return Maybe<AuthorizationGrant>.Some(grant!);
        }
    }

    private static string Key(string code) => $"oauth-code:{code}";
}
