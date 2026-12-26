using Genealogie.Domain.Results;

namespace Genealogie.Domain.Sharing;

public static class ShareLinkErrors
{
    public static readonly Error InvalidLabel =
        new("share_link.invalid_label", "The label is required and must not exceed 100 characters.");

    /// <remarks>Says nothing about why, so that a guessed key learns nothing.</remarks>
    public static readonly Error NotFound =
        new("share_link.not_found", "This share link does not exist or was withdrawn.");
}
