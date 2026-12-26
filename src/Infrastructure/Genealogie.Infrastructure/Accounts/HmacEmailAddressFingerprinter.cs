using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using Genealogie.Application.Accounts;
using Genealogie.Domain.Accounts;

namespace Genealogie.Infrastructure.Accounts;

/// <summary>
/// A keyed hash rather than a plain one: without the key, a fingerprint cannot be matched against a list of
/// known email addresses.
/// </summary>
public sealed class HmacEmailAddressFingerprinter(IOptions<EmailFingerprintOptions> options) : IEmailAddressFingerprinter
{
    private readonly byte[] key = Convert.FromBase64String(options.Value.Key);

    public string Fingerprint(EmailAddress email) =>
        Convert.ToHexStringLower(HMACSHA256.HashData(key, Encoding.UTF8.GetBytes(email.Value)));
}
