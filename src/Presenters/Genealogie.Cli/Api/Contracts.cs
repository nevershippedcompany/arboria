namespace Genealogie.Cli.Api;

// The shapes of the requests and responses of Genealogie.Api, which they must follow.

public sealed record LoginRequest(string Email);

public sealed record CodeConfirmationRequest(string Code);

public sealed record VerificationResponse(Guid VerificationId);

public sealed record AccountResponse(Guid Id, string Email, string Name);

/// <summary>The person of the tree the account holder says they are; both are <c>null</c> until they say so.</summary>
public sealed record IdentificationResponse(Guid? PersonId, string? Name);

public sealed record SessionKeyRequest(string SessionKey);

public sealed record SessionResponse(string AccessToken, DateTimeOffset ExpiresAt, string SessionKey, AccountResponse Account);

/// <summary>The problem details the API answers a failure with; <c>Line</c> points at the faulty line of a file.</summary>
public sealed record ProblemResponse(string? Title, string? Code, int? Line);
