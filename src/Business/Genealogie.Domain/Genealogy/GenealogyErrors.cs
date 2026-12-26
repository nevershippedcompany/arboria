using Genealogie.Domain.Results;

namespace Genealogie.Domain.Genealogy;

public static class GenealogyErrors
{
    public static readonly Error MissingPerson = new("genealogy.person_missing", "The person could not be found.");
    public static readonly Error MissingSource = new("genealogy.source_missing", "The source could not be found.");
    public static readonly Error MissingDocument = new("genealogy.document_missing", "The document could not be found.");
    public static readonly Error SelfParentage = new("genealogy.self_parentage", "A person cannot be their own parent.");
    public static readonly Error DuplicateParentage = new("genealogy.duplicate_parentage", "This parent and child already have an active parentage.");
    public static readonly Error AncestryCycle = new("genealogy.ancestry_cycle", "This parentage would create a cycle in the ancestry.");
    public static readonly Error InvalidPerson = new("genealogy.invalid_person",
        $"A givenName or surname, or else a name, a recordKind ({GenealogyVocabulary.RecordKindCodes}) and a privacy level ({GenealogyVocabulary.PrivacyCodes}) are required.");
    public static readonly Error InvalidDate = new("genealogy.invalid_date",
        $"The date does not match its precision. Accepted: {GenealogyVocabulary.DatePrecisionCodes}.");
    public static readonly Error UnknownCertainty = new("genealogy.unknown_certainty", "Use a certainty level recorded in the genealogy vocabulary.");
    public static readonly Error InvalidSource = new("genealogy.invalid_source",
        $"A title, a kind and an accessLevel ({GenealogyVocabulary.AccessLevelCodes}) are required.");
    public static readonly Error InvalidEvidence = new("genealogy.invalid_evidence",
        $"An evidence role must be one of: {GenealogyVocabulary.EvidenceRoleCodes}; its aspect one of: {GenealogyVocabulary.EvidenceAspectCodes}.");
    public static readonly Error DuplicateEvidence = new("genealogy.duplicate_evidence", "This source already has this evidence role, aspect and citation for the fact.");
    public static readonly Error MissingEvidence = new("genealogy.evidence_missing", "The evidence could not be found.");
    public static readonly Error MissingUnion = new("genealogy.union_missing", "The union that ended could not be found.");
    public static readonly Error InvalidLifeEvent = new("genealogy.invalid_life_event", "The fields do not fit this kind of life event.");
    public static readonly Error NotACandidate = new("genealogy.not_a_candidate",
        "Only a fact that happens once in a life, such as a birth, has a preferred record.");
    public static readonly Error MissingLifeEvent = new("genealogy.life_event_missing", "The life event could not be found.");
    public static readonly Error MissingPlace = new("genealogy.place_missing", "The place could not be found.");
    public static readonly Error MissingParticipant = new("genealogy.participant_missing", "The participant could not be found.");
    public static readonly Error MissingReason = new("genealogy.reason_missing", "Give a reason.");
    public static readonly Error InvalidLifeEventKind = new("genealogy.invalid_life_event_kind",
        $"A life event kind must be one of: {GenealogyVocabulary.LifeEventKindCodes}.");
    public static readonly Error InvalidLocation = new("genealogy.invalid_location", "A location needs a recorded place or the wording of the source.");
    public static readonly Error RuledOutLifeEvent = new("genealogy.life_event_ruled_out", "This life event is ruled out. Reopen it first.");
    public static readonly Error NotRuledOutLifeEvent = new("genealogy.life_event_not_ruled_out", "This life event is not ruled out.");
    public static readonly Error InvalidPlace = new("genealogy.invalid_place",
        $"A place needs a name and a kind ({GenealogyVocabulary.PlaceKindCodes}).");
    public static readonly Error InvalidCoordinates = new("genealogy.invalid_coordinates",
        $"Give latitude (-90 to 90), longitude (-180 to 180) and pointPrecision ({GenealogyVocabulary.PointPrecisionCodes}) together, or none of them.");
    public static readonly Error DuplicatePlace = new("genealogy.duplicate_place", "This place is already recorded. Use the existing one, or correct it.");
    public static readonly Error InvalidParticipant = new("genealogy.invalid_participant",
        $"A participant needs a recorded person or a name, and a role ({GenealogyVocabulary.ParticipantRoleCodes}).");
    public static readonly Error InvalidBatch = new("genealogy.invalid_batch", "A batch needs a key, unique item keys of at most 100 characters, and at most 500 items.");
    public static readonly Error BatchConflict = new("genealogy.batch_conflict", "This batch item was already applied with different content. Correct the record with its own tool.");

    public static readonly Error InvalidCertainty = new("genealogy.certainty_fields", "A certainty level needs a code, a label and a definition.");
    public static readonly Error InvalidReference = new("genealogy.invalid_reference",
        $"Use a kind among {GenealogyVocabulary.ReferenceKindCodes} with the linked records and fields it needs, and a research note status among {GenealogyVocabulary.ResearchNoteStatusCodes}.");

    public static readonly Error SamePerson = new("genealogy.same_person", "Give two different people to merge.");
    public static readonly Error DifferentRecordKinds = new("genealogy.different_record_kinds",
        "Only records of the same recordKind can be merged. If the account holder confirms they are the same individual, correct the recordKind first.");
    public static readonly Error PersonInUse = new("genealogy.person_in_use", "The person is still referred to.");
    public static readonly Error LinkedPeople = new("genealogy.linked_people", "A life event is about both people, so they are not one.");
    public static readonly Error PersonIsAccountHolder = new("genealogy.person_is_account_holder",
        "The account holder said this record is theirs. Merge the other record into it instead, or ask them to take it back in the web application.");
    public static readonly Error PersonIsInvited = new("genealogy.person_is_invited",
        "This person is invited to read the tree. Merge the other record into it instead, or ask the account holder to withdraw the invitation in the web application.");

    public static Error PersonInUseBy(IReadOnlyCollection<Guid> lifeEvents, IReadOnlyCollection<Guid> participants, int references) => PersonInUse with
    {
        Message = $"{PersonInUse.Message} Life events: {Listed(lifeEvents)}. Participants: {Listed(participants)}. Documentary references: {references}. "
            + "Withdraw the life events and participants recorded by mistake first, or merge a duplicate with merge_people. "
            + "Documentary references cannot be withdrawn, only moved by a merge.",
    };

    public static Error LinkedBy(IEnumerable<Guid> lifeEvents) => LinkedPeople with
    {
        Message = $"{LinkedPeople.Message} If they are one, withdraw what was recorded by mistake first: {string.Join(", ", lifeEvents)}.",
    };

    private static string Listed(IReadOnlyCollection<Guid> ids) => ids.Count == 0 ? "none" : string.Join(", ", ids);

    /// <summary>The fields of a life event do not fit its kind, with what that kind expects.</summary>
    public static Error InvalidFieldsOf(LifeEventKindTerm kind) => InvalidLifeEvent with
    {
        Message = $"A life event of kind {kind.Code} expects {kind.Expects} Leave the other optional fields out.",
    };

    public static Error DuplicateOf(Place place) => DuplicatePlace with { Message = $"{DuplicatePlace.Message} Its ID is {place.Id}." };

    /// <summary>An unknown certainty, with the levels recorded so far so the caller can pick one.</summary>
    public static Error UnknownCertaintyAmong(IEnumerable<string> recorded)
    {
        var codes = string.Join(", ", recorded);
        return UnknownCertainty with
        {
            Message = codes.Length == 0
                ? GenealogyVocabulary.NoCertaintyRecorded
                : $"{UnknownCertainty.Message} Recorded levels: {codes}.",
        };
    }
}
