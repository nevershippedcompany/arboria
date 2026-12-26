namespace Genealogie.Domain.Genealogy;

/// <summary>A code of the genealogy vocabulary and what it means.</summary>
public sealed record VocabularyTerm(string Code, string Meaning);

/// <summary>How precisely a date is known, and the form the date takes then.</summary>
public sealed record DatePrecisionTerm(string Code, string Format, string Example, string Meaning);

/// <summary>
/// A kind of life event: what it means, who and what it is about, and the fields it takes. A unique fact happens once
/// in a life, so several records of it are candidates; the others simply add up.
/// </summary>
public sealed record LifeEventKindTerm(string Code, string Meaning, string Expects, bool IsUnique = false,
    int MinimumRelated = 0, int MaximumRelated = 0, IReadOnlyList<VocabularyTerm>? Types = null, bool HasText = false,
    bool NeedsLocation = false, bool HasOrigin = false, bool HasEndDate = false, bool HasUnion = false,
    bool HasUsedSurnames = false);

/// <summary>
/// The closed lists the genealogy validates, and the recommended open ones. Validation, error messages and the
/// descriptions given to assistants all read from here. The <c>…Codes</c> constants exist because attribute
/// arguments must be constants; a test keeps each of them equal to its list.
/// </summary>
public static class GenealogyVocabulary
{
    public const string PersonKind = "person";
    public const string UnidentifiedPerson = "unidentified_person";
    public const string Group = "group";
    public const string DocumentaryIdentity = "documentary_identity";
    public const string RecordKindCodes = PersonKind + ", " + UnidentifiedPerson + ", " + Group + ", " + DocumentaryIdentity;

    public static readonly IReadOnlyList<VocabularyTerm> RecordKinds =
    [
        new(PersonKind, "An identified individual."),
        new(UnidentifiedPerson, "An individual known to exist but not identified, such as an unnamed child."),
        new(Group, "Several people recorded together, such as a household or a family branch."),
        new(DocumentaryIdentity, "A name as it appears in a document, not yet matched to an individual."),
    ];

    public const string PrivateOnly = "private_only";
    public const string Historical = "historical";
    public const string UnknownPrivacy = "unknown";
    public const string PrivacyCodes = PrivateOnly + ", " + Historical + ", " + UnknownPrivacy;

    public static readonly IReadOnlyList<VocabularyTerm> Privacy =
    [
        new(PrivateOnly, "To keep within the family, such as a living person."),
        new(Historical, "Someone of the past, whom nothing prevents from showing."),
        new(UnknownPrivacy, "Not yet decided."),
    ];

    public const string Supports = "supports";
    public const string Context = "context";
    public const string Contradicts = "contradicts";
    public const string EvidenceRoleCodes = Supports + ", " + Context + ", " + Contradicts;

    public static readonly IReadOnlyList<VocabularyTerm> EvidenceRoles =
    [
        new(Supports, "The source backs the fact."),
        new(Context, "The source informs the fact without proving it."),
        new(Contradicts, "The source goes against the fact."),
    ];

    public const string WholeFact = "whole";
    public const string DateAspect = "date";
    public const string PlaceAspect = "place";
    public const string EvidenceAspectCodes = WholeFact + ", " + DateAspect + ", " + PlaceAspect;

    public static readonly IReadOnlyList<VocabularyTerm> EvidenceAspects =
    [
        new(WholeFact, "The evidence is about the whole fact."),
        new(DateAspect, "The evidence is about its date only."),
        new(PlaceAspect, "The evidence is about its place only."),
    ];

    public const string UnknownType = "unknown";
    public const string UnionTypeCodes = "marriage, civil_partnership, cohabitation, affair, unknown";
    public const string UnionEndTypeCodes = "divorce, separation, dissolution, annulment, unknown";
    public const string BurialTypeCodes = "grave, columbarium, scattering, kept_by_family, lost, unknown";
    public const string AdoptionTypeCodes = "simple, full, unknown";

    public static readonly IReadOnlyList<VocabularyTerm> UnionTypes =
    [
        new("marriage", "Marriage."),
        new("civil_partnership", "Civil partnership, such as a PACS."),
        new("cohabitation", "Life together without marriage or civil partnership."),
        new("affair", "Affair or relationship without life together."),
        new(UnknownType, "Union whose nature is not known: do not assume a marriage."),
    ];

    public static readonly IReadOnlyList<VocabularyTerm> UnionEndTypes =
    [
        new("divorce", "Divorce."),
        new("separation", "Separation."),
        new("dissolution", "Dissolution of a civil partnership."),
        new("annulment", "Annulment."),
        new(UnknownType, "End whose nature is not known."),
    ];

    public static readonly IReadOnlyList<VocabularyTerm> BurialTypes =
    [
        new("grave", "Body or ashes laid in a grave or a vault."),
        new("columbarium", "Ashes placed in a columbarium."),
        new("scattering", "Ashes scattered."),
        new("kept_by_family", "Ashes kept by the family."),
        new("lost", "Body lost or never found, such as at sea or at war."),
        new(UnknownType, "Resting place whose nature is not known."),
    ];

    public static readonly IReadOnlyList<VocabularyTerm> AdoptionTypes =
    [
        new("simple", "Simple adoption: the first filiation remains."),
        new("full", "Full adoption: it replaces the first filiation."),
        new(UnknownType, "Adoption whose nature is not known."),
    ];

    public const string Birth = "birth";
    public const string Baptism = "baptism";
    public const string Death = "death";
    public const string Cremation = "cremation";
    public const string Burial = "burial";
    public const string BurialTransfer = "burial_transfer";
    public const string Parentage = "parentage";
    public const string Adoption = "adoption";
    public const string Sibling = "sibling";
    public const string Union = "union";
    public const string UnionEnd = "union_end";
    public const string Move = "move";
    public const string Residence = "residence";
    public const string Occupation = "occupation";
    public const string NameVariant = "name_variant";
    public const string OtherLifeEvent = "other";
    public const string LifeEventKindCodes = Birth + ", " + Baptism + ", " + Death + ", " + Cremation + ", " + Burial + ", "
        + BurialTransfer + ", " + Parentage + ", "
        + Adoption + ", " + Sibling + ", " + Union + ", " + UnionEnd + ", " + Move + ", " + Residence + ", " + Occupation + ", "
        + NameVariant + ", " + OtherLifeEvent;

    public const int MaximumRelatedPeople = 50;

    public static readonly IReadOnlyList<LifeEventKindTerm> LifeEventKinds =
    [
        new(Birth, "Birth.", "person: who was born; no related people.", IsUnique: true),
        new(Baptism, "Baptism.", "person: who was baptised; no related people. Record the godparents as participants.", IsUnique: true),
        new(Death, "Death.", "person: who died; no related people. Widowhood follows from it: do not record it.", IsUnique: true),
        new(Cremation, "Cremation. Record what became of the ashes as a burial.",
            "person: who was cremated; no related people; location: the crematorium.", IsUnique: true),
        new(Burial, "First resting place, of the body or of the ashes.",
            "person: who died; no related people; type: " + BurialTypeCodes
            + "; location: the cemetery when it is known, with the plot as its detail.", IsUnique: true, Types: BurialTypes),
        new(BurialTransfer, "Later move of the remains to another resting place. The burial stays true.",
            "person: whose remains were moved; no related people; location: where to; origin: where from, when known.",
            NeedsLocation: true, HasOrigin: true),
        new(Parentage, "Parent-to-child link. Competing candidate parents may coexist.",
            "person: the parent; related: the child alone.", MinimumRelated: 1, MaximumRelated: 1),
        new(Adoption, "Adoption.", "person: the adopted child; related: one or two adopters; type: " + AdoptionTypeCodes + ".",
            MinimumRelated: 1, MaximumRelated: 2, Types: AdoptionTypes),
        new(Sibling, "Two siblings, useful when their parents are not known.", "person and related: one sibling each.",
            MinimumRelated: 1, MaximumRelated: 1),
        new(Union, "Marriage or any other union of two people.",
            "person and related: one partner each; type: " + UnionTypeCodes + ". date is its start; "
            + "personUsedSurname and partnerUsedSurname: the surname each partner used through this union, when known.",
            MinimumRelated: 1, MaximumRelated: 1, Types: UnionTypes, HasUsedSurnames: true),
        new(UnionEnd, "End of a recorded union, other than by death.",
            "union: the union that ended, which gives its people; type: " + UnionEndTypeCodes + ".", Types: UnionEndTypes, HasUnion: true),
        new(Move, "Move from one place to another.",
            "person: who moved; related: those who moved along; location: where to; origin: where from, when known.",
            MaximumRelated: MaximumRelatedPeople, NeedsLocation: true, HasOrigin: true),
        new(Residence, "Residence attested at a place, such as by a census. It proves no move.",
            "person: who lived there; related: the household; location: where; endDate: when it ended, when known.",
            MaximumRelated: MaximumRelatedPeople, NeedsLocation: true, HasEndDate: true),
        new(Occupation, "Occupation.", "person: who; text: the occupation as worded; endDate: when it ended, when known.",
            HasText: true, HasEndDate: true),
        new(NameVariant, "Another spelling or name.", "person: who; text: the name as written in the source.", HasText: true),
        new(OtherLifeEvent, "Any other fact, such as an engagement or a marriage contract.",
            "person: who; related: the others concerned; text: what happened, in a few words.",
            MaximumRelated: MaximumRelatedPeople, HasText: true),
    ];

    public static LifeEventKindTerm? LifeEventKind(string code) => LifeEventKinds.FirstOrDefault(term => term.Code == code);

    public const string ParticipantRoleCodes = "witness, godfather, godmother, declarant, officiant, other";

    public static readonly IReadOnlyList<VocabularyTerm> ParticipantRoles =
    [
        new("witness", "Witness."),
        new("godfather", "Godfather."),
        new("godmother", "Godmother."),
        new("declarant", "Person who declared the fact to the registrar."),
        new("officiant", "Registrar, priest or other person who drew up the record."),
        new("other", "Another role: say which in the note."),
    ];

    public const string PlaceKindCodes = "country, region, department, commune, parish, hamlet, cemetery, address, other";

    public static readonly IReadOnlyList<VocabularyTerm> PlaceKinds =
    [
        new("country", "Country."),
        new("region", "Region, province or state."),
        new("department", "Department or county."),
        new("commune", "Commune, town or village."),
        new("parish", "Parish."),
        new("hamlet", "Hamlet or locality."),
        new("cemetery", "Cemetery or churchyard. Record it apart from its commune to locate a grave."),
        new("address", "Street address or building."),
        new("other", "Another kind of place, such as a battlefield."),
    ];

    public const string PointPrecisionCodes = "address, hamlet, commune, department";

    public static readonly IReadOnlyList<VocabularyTerm> PointPrecisions =
    [
        new("address", "The point is the exact spot."),
        new("hamlet", "The point is the centre of a hamlet or locality."),
        new("commune", "The point is the centre of a commune."),
        new("department", "The point is only somewhere in the department or a wider area."),
    ];

    public const string PublicAccess = "public";
    public const string PrivateAccess = "private";
    public const string MixedAccess = "mixed";
    public const string AccessLevelCodes = PublicAccess + ", " + PrivateAccess + ", " + MixedAccess;

    public static readonly IReadOnlyList<VocabularyTerm> SourceAccessLevels =
    [
        new(PublicAccess, "Anyone may consult the source itself."),
        new(PrivateAccess, "The source is private, such as family papers."),
        new(MixedAccess, "Part of the source is private."),
    ];

    public const string SourceLink = "source_link";
    public const string PersonSource = "person_source";
    public const string ResearchNote = "research_note";
    public const string ProfileReference = "profile_reference";
    public const string ProfilePerson = "profile_person";
    public const string ReferenceKindCodes = SourceLink + ", " + PersonSource + ", " + ResearchNote + ", " + ProfileReference + ", " + ProfilePerson;

    public static readonly IReadOnlyList<VocabularyTerm> DocumentaryReferenceKinds =
    [
        new(SourceLink, "An external http(s) link of a source: give sourceId, title and reference (the URL)."),
        new(PersonSource, "A person cited in a source: give personId and sourceId, and an optional note as content."),
        new(ResearchNote, "A research note: give title (category), content and status, optionally personId or sourceId."),
        new(ProfileReference, "A profile in another tree or site: give title and reference. It is a reference, never a fact."),
        new(ProfilePerson, "A person a profile reference describes: give personId and profileId."),
    ];

    public const string OpenNote = "open";
    public const string ResolvedNote = "resolved";
    public const string InformationNote = "information";
    public const string ResearchNoteStatusCodes = OpenNote + ", " + ResolvedNote + ", " + InformationNote;

    public static readonly IReadOnlyList<VocabularyTerm> ResearchNoteStatuses =
    [
        new(OpenNote, "A question still to answer."),
        new(ResolvedNote, "A question answered."),
        new(InformationNote, "A note to keep, with no question."),
    ];

    public const string DatePrecisionCodes =
        "day (yyyy-MM-dd), month (yyyy-MM), year (yyyy), approx_year (yyyy), before_day (yyyy-MM-dd), "
        + "after_day (yyyy-MM-dd), before_year (yyyy), after_year (yyyy); give value and precision together or neither";

    public static readonly IReadOnlyList<DatePrecisionTerm> DatePrecisions =
    [
        new("day", "yyyy-MM-dd", "1842-03-12", "On that day."),
        new("month", "yyyy-MM", "1842-03", "During that month."),
        new("year", "yyyy", "1842", "During that year."),
        new("approx_year", "yyyy", "1842", "Around that year."),
        new("before_day", "yyyy-MM-dd", "1842-03-12", "Before that day."),
        new("after_day", "yyyy-MM-dd", "1842-03-12", "After that day."),
        new("before_year", "yyyy", "1842", "Before that year."),
        new("after_year", "yyyy", "1842", "After that year."),
    ];

    /// <summary>Recommended, not enforced: another source kind is accepted with a warning.</summary>
    public static readonly IReadOnlyList<VocabularyTerm> RecommendedSourceKinds =
    [
        new("civil_record", "Civil registration record: birth, marriage or death certificate."),
        new("parish_record", "Parish register entry: baptism, marriage or burial."),
        new("census", "Census or population list."),
        new("notarial_record", "Notarial deed: contract, inventory, will."),
        new("military_record", "Military register or record."),
        new("newspaper", "Press article or clipping."),
        new("photograph", "Photograph."),
        new("letter", "Letter or private correspondence."),
        new("family_testimony", "Recollection or statement of a family member."),
        new("collaborative_tree", "Online collaborative tree or genealogy site."),
        new("other", "Any other kind of source."),
    ];

    /// <summary>The level of what an account holder said of themselves when they started their tree.</summary>
    public const string SelfDeclared = "DECLARE";

    public const string NoCertaintyRecorded =
        "No certainty level is recorded yet. The account holder defines them: create each with record_certainty before any life event.";

    public static bool Allows(this IReadOnlyList<VocabularyTerm> terms, string? code) => terms.Any(term => term.Code == code);

    public static string Codes(this IReadOnlyList<VocabularyTerm> terms) => string.Join(", ", terms.Select(term => term.Code));

    public static DatePrecisionTerm? DatePrecision(string? code) => DatePrecisions.FirstOrDefault(term => term.Code == code);

    public static string? SourceKindWarning(string kind) =>
        RecommendedSourceKinds.Allows(kind) ? null
            : $"The source kind '{kind}' is not in the recommended list; it was kept as given. Check get_genealogy_vocabulary for an equivalent.";
}
