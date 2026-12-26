using System.ComponentModel;
using Genealogie.Domain.Genealogy;
using static Genealogie.Domain.Genealogy.GenealogyVocabulary;

namespace Genealogie.Application.Genealogy;

/// <summary>How the references of an input are resolved: recorded IDs alone, or the keys of a batch as well.</summary>
public interface IReferences
{
    Guid Person(string reference);
    Guid Place(string reference);
    Guid Source(string reference);
    Guid LifeEvent(string reference);
}

/// <summary>References are IDs of recorded items. Anything else matches nothing, and is then refused as missing.</summary>
public sealed class RecordedReferences : IReferences
{
    public static readonly RecordedReferences Instance = new();

    public Guid Person(string reference) => Id(reference);
    public Guid Place(string reference) => Id(reference);
    public Guid Source(string reference) => Id(reference);
    public Guid LifeEvent(string reference) => Id(reference);

    private static Guid Id(string reference) => Guid.TryParse(reference, out var id) ? id : Guid.Empty;
}

public sealed record DateInput(
    [property: Description("The date as the source words it.")] string Wording = "",
    [property: Description("The normalized date, in the format of precision.")] string? Value = null,
    [property: Description("One of: " + DatePrecisionCodes + ".")] string? Precision = null,
    [property: Description("A certainty code, only when the date is more or less certain than the fact.")] string? Certainty = null)
{
    public HistoricalDate ToDate() => new(Wording, Value, Precision, Certainty);
}

public sealed record LocationInput(
    [property: Description("The recorded place: its ID or, in a batch, its key. Search for it before recording a new one.")] string? Place = null,
    [property: Description("The place as the source words it. Required without a recorded place.")] string Wording = "",
    [property: Description("A detail within the place, such as a street, a farm or a parish.")] string Detail = "",
    [property: Description("A certainty code, only when the place is more or less certain than the fact.")] string? Certainty = null)
{
    public Location ToLocation(IReferences references) => new(Place is null ? null : references.Place(Place), Wording, Detail, Certainty);
}

public sealed record LifeEventInput(
    [property: Description("One of: " + LifeEventKindCodes + ". get_genealogy_vocabulary tells what each expects.")] string Kind,
    [property: Description("A certainty code recorded in the vocabulary (get_genealogy_vocabulary).")] string Certainty,
    [property: Description("The person: an ID or, in a batch, a key. For a parentage, the parent. Leave out for union_end.")] string? Person = null,
    [property: Description("The other people, by ID or batch key: the child of a parentage, the other partner of a union, those who moved along…")] IReadOnlyList<string>? Related = null,
    [property: Description("For burial: " + BurialTypeCodes + ". For union: " + UnionTypeCodes + ". For union_end: " + UnionEndTypeCodes + ". For adoption: " + AdoptionTypeCodes + ".")] string? Type = null,
    [property: Description("The occupation, the name variant, or what happened for kind other.")] string? Text = null,
    [property: Description("When it happened, or started.")] DateInput? Date = null,
    [property: Description("When it ended, for residence and occupation.")] DateInput? EndDate = null,
    [property: Description("Where it happened. For a move or a burial_transfer, where to.")] LocationInput? Location = null,
    [property: Description("For a move or a burial_transfer, where from.")] LocationInput? Origin = null,
    [property: Description("For union_end, the union that ended: an ID or, in a batch, a key.")] string? Union = null,
    [property: Description("For union, the surname the person used through it, such as a married name. Only when attested or told: never assume it.")] string? PersonUsedSurname = null,
    [property: Description("For union, the surname the other partner used through it. Only when attested or told: never assume it.")] string? PartnerUsedSurname = null,
    [property: Description("Optional note, also shown by a share link.")] string Note = "")
{
    public LifeEvent ToLifeEvent(Guid id, IReferences references) => new(Kind, new LifeEventDetails(id,
        Person is null ? Guid.Empty : references.Person(Person), Date?.ToDate(), Location?.ToLocation(references), Certainty, Note,
        Related is null or [] ? null : [.. Related.Select(references.Person)], Type, Text, EndDate?.ToDate(),
        Origin?.ToLocation(references), Union is null ? null : references.LifeEvent(Union),
        TrimmedOrNull(PersonUsedSurname), TrimmedOrNull(PartnerUsedSurname)));

    private static string? TrimmedOrNull(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();
}

public sealed record PlaceInput(
    [property: Description("The name of the place, such as the commune.")] string Name,
    [property: Description("One of: " + PlaceKindCodes + ".")] string Kind,
    [property: Description("What it lies in, from near to far, such as \"Orne, France\". It tells namesakes apart.")] string Within = "",
    [property: Description("Its official code, such as the INSEE code of a French commune. Look it up: never guess it.")] string OfficialCode = "",
    [property: Description("Latitude in decimal degrees. Look it up: never guess it.")] double? Latitude = null,
    [property: Description("Longitude in decimal degrees, negative to the west.")] double? Longitude = null,
    [property: Description("What the point stands for, with coordinates only, one of: " + PointPrecisionCodes + ".")] string? PointPrecision = null,
    [property: Description("Optional note, also shown by a share link.")] string Note = "")
{
    public Place ToPlace(Guid id) => new(id, Name, Kind, Within, OfficialCode, Latitude, Longitude, PointPrecision, Note);
}

public sealed record ParticipantInput(
    [property: Description("The life event: an ID or, in a batch, a key.")] string LifeEvent,
    [property: Description("One of: " + ParticipantRoleCodes + ".")] string Role,
    [property: Description("The recorded person, by ID or batch key. Leave out when only a name is known.")] string? Person = null,
    [property: Description("The name as written in the source. Required without a recorded person.")] string Name = "",
    [property: Description("Optional note, also shown by a share link.")] string Note = "")
{
    public Participant ToParticipant(Guid id, IReferences references) =>
        new(id, references.LifeEvent(LifeEvent), Person is null ? null : references.Person(Person), Name, Role, Note);
}

public sealed record EvidenceInput(
    [property: Description("The life event: an ID or, in a batch, a key.")] string LifeEvent,
    [property: Description("The source: an ID or, in a batch, a key.")] string Source,
    [property: Description("One of: " + EvidenceRoleCodes + ".")] string Role,
    [property: Description("What it is about, one of: " + EvidenceAspectCodes + ".")] string Aspect = WholeFact,
    [property: Description("Where in the source: certificate number, folio, page.")] string Citation = "",
    [property: Description("Optional note, also shown by a share link.")] string Note = "")
{
    public Evidence ToEvidence(IReferences references) =>
        new(references.LifeEvent(LifeEvent), references.Source(Source), Role, Note, Aspect, Citation);
}

public sealed record SourceInput(
    [property: Description("The title of the source.")] string Title,
    [property: Description("Preferably a recommended source kind, such as civil_record or newspaper (get_genealogy_vocabulary).")] string Kind,
    [property: Description("One of: " + AccessLevelCodes + ".")] string AccessLevel,
    [property: Description("Where the source is kept: archive, call number…")] string Reference = "",
    [property: Description("What the source says, in short.")] string Summary = "",
    [property: Description("What the source cannot prove, or its doubts.")] string Limitations = "")
{
    public Source ToSource(Guid id) => new(id, Title, Kind, AccessLevel, Reference, Summary, Limitations);
}
