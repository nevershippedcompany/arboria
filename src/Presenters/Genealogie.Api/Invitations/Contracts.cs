namespace Genealogie.Api.Invitations;

public sealed record InvitationRequest(Guid PersonId, string? Email);

public sealed record CreatedInvitationResponse(Guid Id);

/// <summary>An invitation with the page to send the relative to, which opens nothing by itself and can be shown again.</summary>
public sealed record SentInvitationResponse(
    Guid Id, Guid PersonId, string PersonName, string Email, DateTimeOffset CreatedAt, bool IsAccepted, string Url);

public sealed record ReceivedInvitationResponse(Guid Id, string InviterName, Guid PersonId, string PersonName, bool IsAccepted);
