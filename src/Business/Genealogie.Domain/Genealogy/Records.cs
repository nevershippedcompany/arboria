namespace Genealogie.Domain.Genealogy;

/// <summary>
/// Someone of the tree. The name is what is shown: made of the given name and the surname once either is known, and
/// as recorded otherwise, as for a group or a record made before names had parts.
/// </summary>
public sealed record Person(Guid Id, string Name, string RecordKind, string Privacy, string Note = "",
    string GivenName = "", string OtherGivenNames = "", string Surname = "")
{
    /// <summary>The same person, the parts of their name trimmed and the name shown made of them.</summary>
    public Person WithNameFromParts()
    {
        var (givenName, surname) = (Trimmed(GivenName), Trimmed(Surname));
        var fullName = $"{givenName} {surname}".Trim();
        return this with
        {
            Name = fullName.Length > 0 ? fullName : Name,
            GivenName = givenName,
            OtherGivenNames = Trimmed(OtherGivenNames),
            Surname = surname,
        };
    }

    /// <summary>Given names written with the commas of a civil record, separated by spaces instead.</summary>
    public static string SeparateGivenNames(string? names) =>
        string.Join(' ', (names ?? "").Split([',', ';', ' '], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));

    /// <summary>Every given name in order, then the surname.</summary>
    public string CompleteName() =>
        string.Join(' ', new[] { GivenName, OtherGivenNames, Surname }.Where(part => part.Length > 0));

    // An assistant may send null for a part it does not know.
    private static string Trimmed(string? part) => part?.Trim() ?? "";
}

public sealed record Source(Guid Id, string Title, string Kind, string AccessLevel,
    string Reference = "", string Summary = "", string Limitations = "", string PeopleMentioned = "", string? ConsultedOn = null);

/// <summary>
/// What a source says about a life event: about all of it, its date or its place, and where in the source
/// (certificate number, folio, page).
/// </summary>
public sealed record Evidence(Guid FactId, Guid SourceId, string Role, string Note = "",
    string Aspect = GenealogyVocabulary.WholeFact, string Citation = "")
{
    public EvidenceKey Key() => new(FactId, SourceId, Role, Aspect, Citation);
}

/// <summary>What tells two pieces of evidence apart: the same source can back a fact at two different pages.</summary>
public sealed record EvidenceKey(Guid FactId, Guid SourceId, string Role, string Aspect, string Citation);

public sealed record Certainty(Guid Id, string Code, string Label, string Definition, int Order);
public sealed record Document(Guid Id, Guid SourceId, string Title, string Reference, string Filename, string MediaType, int Size);

/// <summary>Preserves the original documentary fields, with resolved references alongside them.</summary>
public sealed record DocumentaryRecord(Guid Id, string Kind, Guid? PersonId, Guid? SourceId,
    Guid? ProfileId, IReadOnlyDictionary<string, string?> Fields);
