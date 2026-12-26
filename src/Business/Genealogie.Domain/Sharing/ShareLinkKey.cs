using Genealogie.Domain.Results;

namespace Genealogie.Domain.Sharing;

/// <summary>What the holder of a share link presents to read the tree: which link it is, and its secret.</summary>
public sealed record ShareLinkKey(ShareLinkId LinkId, string Secret)
{
    private const char Separator = '.';

    public string Value => $"{LinkId}{Separator}{Secret}";

    public static Result<ShareLinkKey> Create(string? candidate)
    {
        var parts = candidate?.Split(Separator) ?? [];

        return parts is [var id, { Length: > 0 } secret] && Guid.TryParse(id, out var linkId)
            ? new ShareLinkKey(new ShareLinkId(linkId), secret)
            : ShareLinkErrors.NotFound;
    }

    public override string ToString() => $"{LinkId}{Separator}***";
}
