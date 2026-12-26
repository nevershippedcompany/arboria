namespace Genealogie.Api.Sharing;

public sealed record ShareLinkRequest(string? Label);

public sealed record ShareLinkResponse(Guid Id, string Label, DateTimeOffset CreatedAt);

/// <summary>A new link with the address to give away, which is never shown again.</summary>
public sealed record CreatedShareLinkResponse(ShareLinkResponse Link, string Url);
