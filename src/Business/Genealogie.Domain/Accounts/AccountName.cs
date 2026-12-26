using Genealogie.Domain.Results;

namespace Genealogie.Domain.Accounts;

/// <summary>
/// The name the account holder wants to be called by. Its parts are <c>null</c> when only the whole name was given.
/// </summary>
public sealed record AccountName
{
    private const int MaximumLength = 100;

    private AccountName(string value, NameParts? parts = null) => (Value, Parts) = (value, parts);

    public string Value { get; }
    public NameParts? Parts { get; }

    public static Result<AccountName> Create(string? candidate)
    {
        var trimmed = candidate?.Trim() ?? string.Empty;

        return trimmed.Length is > 0 and <= MaximumLength
            ? new AccountName(trimmed)
            : AccountErrors.InvalidName;
    }

    public static Result<AccountName> Create(string? givenName, string? surname) =>
        NameParts.Create(givenName, surname).Map(parts => new AccountName(parts.ToString(), parts));

    public override string ToString() => Value;
}
