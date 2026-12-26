using Genealogie.Domain.Results;

namespace Genealogie.Domain.Sharing;

/// <summary>Whom a link was made for, so that the right one can be withdrawn later.</summary>
public sealed record ShareLinkLabel
{
    private const int MaximumLength = 100;

    private ShareLinkLabel(string value) => Value = value;

    public string Value { get; }

    public static Result<ShareLinkLabel> Create(string? candidate)
    {
        var trimmed = candidate?.Trim() ?? string.Empty;

        return trimmed.Length is > 0 and <= MaximumLength
            ? new ShareLinkLabel(trimmed)
            : ShareLinkErrors.InvalidLabel;
    }

    public override string ToString() => Value;
}
