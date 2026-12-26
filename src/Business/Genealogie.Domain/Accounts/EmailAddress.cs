using System.Text.RegularExpressions;
using Genealogie.Domain.Results;

namespace Genealogie.Domain.Accounts;

/// <summary>An email address, normalised so that two spellings of the same address are equal.</summary>
public sealed partial record EmailAddress
{
    private const int MaximumLength = 254;

    private EmailAddress(string value) => Value = value;

    public string Value { get; }

    public static Result<EmailAddress> Create(string? candidate)
    {
        var normalised = candidate?.Trim().ToLowerInvariant() ?? string.Empty;

        return normalised.Length <= MaximumLength && Shape().IsMatch(normalised)
            ? new EmailAddress(normalised)
            : AccountErrors.InvalidEmailAddress;
    }

    public override string ToString() => Value;

    [GeneratedRegex(@"^[^@\s]+@[^@\s]+\.[^@\s]+$")]
    private static partial Regex Shape();
}
