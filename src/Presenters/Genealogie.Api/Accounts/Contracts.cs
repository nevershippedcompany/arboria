namespace Genealogie.Api.Accounts;

/// <summary>The name in its parts. A page of the web client loaded before they were asked still sends <c>Name</c> alone.</summary>
public sealed record RegistrationRequest(string? Email, string? Name = null, string? GivenName = null, string? Surname = null);

public sealed record LoginRequest(string? Email);

public sealed record CodeConfirmationRequest(string? Code);

public sealed record VerificationResponse(Guid VerificationId);

/// <summary>The parts of the name are <c>null</c> for an account opened before they were asked.</summary>
public sealed record AccountResponse(Guid Id, string Email, string Name, string? GivenName = null, string? Surname = null);

public sealed record SessionKeyRequest(string? SessionKey);

/// <summary>An access token to present on every request, and the session key that renews it once it expires.</summary>
public sealed record SessionResponse(string AccessToken, DateTimeOffset ExpiresAt, string SessionKey, AccountResponse Account);
