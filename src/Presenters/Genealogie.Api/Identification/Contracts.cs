namespace Genealogie.Api.Identification;

public sealed record IdentificationRequest(Guid PersonId);

/// <summary>
/// The first record of an empty tree. The surname is <c>null</c> when the holder does not know the one they had at birth,
/// or would rather not say: the record then carries the name in use only.
/// </summary>
public sealed record StartTreeRequest(string? GivenName, string? OtherGivenNames, string? SurnameInUse, string? SurnameAtBirth,
    DateOnly? BirthDate, BirthplaceRequest? Birthplace);

/// <summary>A commune picked in the directory, or else the place as it was typed.</summary>
public sealed record BirthplaceRequest(string? Wording, CommuneRequest? Commune);

public sealed record CommuneRequest(string Name, string Within, string OfficialCode, double? Latitude, double? Longitude);

/// <summary>The person the account holder says they are, or <c>null</c>.</summary>
public sealed record IdentificationResponse(Guid? PersonId, string? Name);

public sealed record StartedTreeResponse(Guid PersonId);
