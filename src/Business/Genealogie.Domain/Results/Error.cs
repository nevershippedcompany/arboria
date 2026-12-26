namespace Genealogie.Domain.Results;

/// <summary>The reason an expected business operation failed.</summary>
public sealed record Error(string Code, string Message);
