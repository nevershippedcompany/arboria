using System.Security.Cryptography;
using System.Text;
using Genealogie.Domain.Results;

namespace Genealogie.Domain.Verifications;

/// <summary>A short numeric code sent to an email address to prove its owner is the one acting.</summary>
public sealed record OneTimeCode
{
    public const int Length = 6;

    private OneTimeCode(string value) => Value = value;

    public string Value { get; }

    public static Result<OneTimeCode> Create(string? candidate)
    {
        var trimmed = candidate?.Trim() ?? string.Empty;

        return trimmed.Length == Length && trimmed.All(char.IsAsciiDigit)
            ? new OneTimeCode(trimmed)
            : VerificationErrors.InvalidCodeFormat;
    }

    /// <remarks>Compared in constant time so that response timing reveals nothing about the expected code.</remarks>
    public bool Matches(OneTimeCode other) =>
        CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(Value), Encoding.ASCII.GetBytes(other.Value));

    public override string ToString() => Value;
}
