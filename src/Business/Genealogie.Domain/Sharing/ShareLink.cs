using Genealogie.Domain.Accounts;

namespace Genealogie.Domain.Sharing;

/// <summary>A link in use: whoever holds its key reads the whole tree of its owner, without an account.</summary>
public sealed record ShareLink(ShareLinkId Id, AccountId Owner, ShareLinkLabel Label, string SecretFingerprint, DateTimeOffset CreatedAt);
