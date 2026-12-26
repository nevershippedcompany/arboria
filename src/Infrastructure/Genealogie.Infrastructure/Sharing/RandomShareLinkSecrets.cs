using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using Genealogie.Application.Sharing;

namespace Genealogie.Infrastructure.Sharing;

/// <remarks>The secrets are random and long, so a plain hash is enough: there is nothing to guess them from.</remarks>
public sealed class RandomShareLinkSecrets : IShareLinkSecrets
{
    private const int SecretSize = 32;

    public string Generate() => Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(SecretSize));

    public string Fingerprint(string secret) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(secret)));

    /// <remarks>Compared in constant time so that response timing reveals nothing about the expected secret.</remarks>
    public bool Matches(string secret, string fingerprint) =>
        CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(Fingerprint(secret)), Encoding.ASCII.GetBytes(fingerprint));
}
