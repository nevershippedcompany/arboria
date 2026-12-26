using Genealogie.Application.Genealogy;
using Genealogie.Domain.Accounts;

namespace Genealogie.Application.Identification.StartTree;

/// <summary>
/// What the holder says of themselves. <c>Name</c> is the one they go by; <c>SurnameAtBirth</c> is empty when they do not
/// know it, or would rather not say.
/// </summary>
public sealed record StartTreeCommand(AccountId Actor, NameParts Name, string? SurnameAtBirth, string OtherGivenNames,
    DateOnly? BirthDate, Birthplace? Birthplace);

/// <summary>A commune of the directory, or else the place in the holder's words.</summary>
public sealed record Birthplace(string Wording, Commune? Commune);
