using System.ComponentModel;
using System.Globalization;
using Genealogie.Api.Authentication;
using Genealogie.Api.OAuth;
using Genealogie.Application.Genealogy;
using Genealogie.Domain.Accounts;
using Genealogie.Domain.Genealogy;
using Genealogie.Domain.Results;
using Microsoft.Extensions.Options;
using ModelContextProtocol;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using static Genealogie.Domain.Genealogy.GenealogyVocabulary;

namespace Genealogie.Api.Mcp;

/// <summary>Every tool acts on the tree of the account holder who authorized the assistant, and on no other.</summary>
[McpServerToolType]
public static class GenealogyTools
{
    private const string OptionalNote = "Optional note, also shown by a share link.";

    [McpServerTool(Name = "get_genealogy_vocabulary", ReadOnly = true, Idempotent = true, OpenWorld = false)]
    [Description("List every code genealogy writes accept: record kinds, privacy levels, life event kinds and " +
        "what each expects, participant roles, place kinds, evidence roles and aspects, " +
        "source access levels, documentary reference kinds, date precisions with their format and an example, " +
        "recommended source kinds, and the certainty levels the account holder has recorded. Read it before any write.")]
    public static Task<Vocabulary> GetVocabulary(ReadVocabulary read, RequestContext<CallToolRequestParams> request,
        CancellationToken token) => read.Execute(Actor(request), token);

    [McpServerTool(Name = "search_genealogy", ReadOnly = true, OpenWorld = false)]
    [Description("Search the people, places and sources by name or title, and return their IDs, with the documents of each source.")]
    public static async Task<object> Search(
        [Description("Part of the name of a person or place, or of a source title; case and accents are ignored.")] string query,
        RequestContext<CallToolRequestParams> request, ReadTree read, CancellationToken token)
    {
        var tree = await read.Execute(new ReadTreeQuery(Actor(request)), token);
        return new
        {
            People = tree.People.Select(person => (Person: person, UsedSurnames: tree.UsedSurnamesOf(person.Id)))
                .Where(entry => NamesOf(entry.Person, entry.UsedSurnames).Any(name => Mentions(name, query))).Take(25)
                .Select(entry => new
                {
                    entry.Person.Id,
                    entry.Person.Name,
                    entry.Person.GivenName,
                    entry.Person.OtherGivenNames,
                    entry.Person.Surname,
                    entry.UsedSurnames,
                    entry.Person.RecordKind,
                }),
            Places = tree.Places.Where(place => Mentions(place.Name, query)).Take(25),
            Sources = tree.Sources.Where(source => Mentions(source.Title, query)).Take(25)
                .Select(source => new
                {
                    source.Id,
                    source.Title,
                    Documents = tree.Documents.Where(document => document.SourceId == source.Id)
                        .Select(document => new { document.Id, document.Title, document.Reference, document.Filename }),
                }),
        };
    }

    [McpServerTool(Name = "read_person", ReadOnly = true, OpenWorld = false)]
    [Description("Read a person's life events with their IDs, places, participants and evidence. isRetained marks the " +
        "record shown among several candidates; when none is, the doubt is still open.")]
    public static async Task<object> ReadPerson(
        [Description("The ID of the person, from search_genealogy.")] Guid personId,
        RequestContext<CallToolRequestParams> request, ReadTree read, CancellationToken token)
    {
        var tree = await read.Execute(new ReadTreeQuery(Actor(request)), token);
        var person = tree.People.FirstOrDefault(entry => entry.Id == personId) ?? throw Failure(GenealogyErrors.MissingPerson);
        var lifeEvents = tree.LifeEvents.Where(item => item.PersonId == personId || item.RelatedIds.Contains(personId)).ToArray();
        var ids = lifeEvents.Select(item => item.Id).ToHashSet();
        var people = lifeEvents.SelectMany(item => item.RelatedIds.Append(item.PersonId)).ToHashSet();
        var places = lifeEvents.SelectMany(item => new[] { item.Location?.PlaceId, item.Origin?.PlaceId }).OfType<Guid>().ToHashSet();
        return new
        {
            Person = person,
            LifeEvents = lifeEvents,
            People = tree.People.Where(entry => people.Contains(entry.Id)).Select(entry => new { entry.Id, entry.Name }),
            Places = tree.Places.Where(place => places.Contains(place.Id)),
            Participants = tree.Participants.Where(participant => ids.Contains(participant.LifeEventId)),
            Evidence = tree.Evidence.Where(evidence => ids.Contains(evidence.FactId)),
            tree.Certainties,
        };
    }

    [McpServerTool(Name = "create_person", ReadOnly = false, OpenWorld = false)]
    [Description("Create a person, an unidentified person, a group or a documentary identity.")]
    public static Task<object> CreatePerson(
        [Description("One of: " + RecordKindCodes + ".")] string recordKind,
        [Description("One of: " + PrivacyCodes + ".")] string privacy,
        RecordPerson record, RequestContext<CallToolRequestParams> request, CancellationToken token,
        [Description(OptionalNote)] string note = "",
        [Description(PersonNameHelp.Name)] string name = "",
        [Description(PersonNameHelp.GivenName)] string givenName = "",
        [Description(PersonNameHelp.OtherGivenNames)] string otherGivenNames = "",
        [Description(PersonNameHelp.Surname)] string surname = "") =>
        SavePerson(new Person(Guid.Empty, name, recordKind, privacy, note, givenName, otherGivenNames, surname), record, request, token);

    [McpServerTool(Name = "correct_person", ReadOnly = false, OpenWorld = false)]
    [Description("Replace the current description of a person by appending a correction. Give every field again: those left out are cleared.")]
    public static Task<object> CorrectPerson(
        [Description("The ID of the person to correct.")] Guid id,
        [Description("One of: " + RecordKindCodes + ".")] string recordKind,
        [Description("One of: " + PrivacyCodes + ".")] string privacy,
        RecordPerson record, RequestContext<CallToolRequestParams> request, CancellationToken token,
        [Description(OptionalNote)] string note = "",
        [Description(PersonNameHelp.Name)] string name = "",
        [Description(PersonNameHelp.GivenName)] string givenName = "",
        [Description(PersonNameHelp.OtherGivenNames)] string otherGivenNames = "",
        [Description(PersonNameHelp.Surname)] string surname = "") =>
        SavePerson(new Person(Existing(id, GenealogyErrors.MissingPerson), name, recordKind, privacy, note, givenName, otherGivenNames, surname), record, request, token);

    [McpServerTool(Name = "merge_people", ReadOnly = false, Destructive = true, OpenWorld = false)]
    [Description("Merge two records of the same person: everything about the absorbed one moves to the kept one. Facts that disagree " +
        "remain as candidates; a parentage both had is withdrawn once, its evidence kept. The name and note of the absorbed record are " +
        "reported, not carried over: use correct_person or a name_variant. There is no undo: show the dry run to the account holder and " +
        "have them confirm before applying. Never merge on a similar name alone.")]
    public static async Task<MergeReport> MergePeople(
        [Description("The ID of the person to keep.")] Guid keptId,
        [Description("The ID of the duplicate, which leaves the tree.")] Guid absorbedId,
        [Description("Why they are the same person, in a few words. It is kept in history.")] string reason,
        MergePeople merge,
        RequestContext<CallToolRequestParams> request, CancellationToken token,
        [Description("True (the default) to only report what would happen; false to merge.")] bool dryRun = true) =>
        Unwrap(await merge.Execute(new MergePeopleCommand(Actor(request), keptId, absorbedId, reason, dryRun), token));

    [McpServerTool(Name = "withdraw_person", ReadOnly = false, Destructive = true, OpenWorld = false)]
    [Description("Withdraw a person recorded by mistake, once nothing refers to them; a refusal lists what still does. Ask the account " +
        "holder to confirm first. For a duplicate, use merge_people. The event remains in history.")]
    public static Task<object> WithdrawPerson(
        [Description("The ID of the person to withdraw.")] Guid id,
        [Description("Why, in a few words. It is kept in history.")] string reason,
        WithdrawPerson withdraw,
        RequestContext<CallToolRequestParams> request, CancellationToken token) =>
        WithId(withdraw.Execute(new WithdrawPersonCommand(Actor(request), id, reason), token));

    [McpServerTool(Name = "record_life_event", ReadOnly = false, OpenWorld = false)]
    [Description("Record a fact in someone's life: birth, parentage, union, move, death… Give the date, place, certainty and note " +
        "together. Record another candidate rather than correcting when sources disagree. Warnings report inconsistent dates.")]
    public static Task<SavedLifeEvent> RecordLifeEvent(
        [Description("The life event.")] LifeEventInput lifeEvent,
        RecordLifeEvent record,
        RequestContext<CallToolRequestParams> request, CancellationToken token) =>
        SaveLifeEvent(Guid.Empty, lifeEvent, record, request, token);

    [McpServerTool(Name = "correct_life_event", ReadOnly = false, OpenWorld = false)]
    [Description("Replace what a life event says, by ID. Give every field again: those left out are cleared. Its kind and person cannot change.")]
    public static Task<SavedLifeEvent> CorrectLifeEvent(
        [Description("The ID of the life event to correct.")] Guid id,
        [Description("The life event, complete.")] LifeEventInput lifeEvent,
        RecordLifeEvent record,
        RequestContext<CallToolRequestParams> request, CancellationToken token) =>
        SaveLifeEvent(Existing(id, GenealogyErrors.MissingLifeEvent), lifeEvent, record, request, token);

    [McpServerTool(Name = "prefer_life_event", ReadOnly = false, OpenWorld = false)]
    [Description("Choose the record to show among several candidates for a birth, baptism, death, cremation or burial. The others are kept.")]
    public static Task<object> PreferLifeEvent(
        [Description("The ID of the life event to show.")] Guid id,
        PreferLifeEvent prefer,
        RequestContext<CallToolRequestParams> request, CancellationToken token) =>
        WithId(prefer.Execute(new PreferLifeEventCommand(Actor(request), id), token));

    [McpServerTool(Name = "rule_out_life_event", ReadOnly = false, OpenWorld = false)]
    [Description("Dismiss a candidate after study, such as a namesake. It stays visible with its reason. Use withdraw_life_event for a typing mistake.")]
    public static Task<object> RuleOutLifeEvent(
        [Description("The ID of the life event to dismiss.")] Guid id,
        [Description("Why, in a few words. It is kept in history.")] string reason,
        RuleOutLifeEvent ruleOut,
        RequestContext<CallToolRequestParams> request, CancellationToken token) =>
        WithId(ruleOut.Execute(new RuleOutLifeEventCommand(Actor(request), id, reason), token));

    [McpServerTool(Name = "reopen_life_event", ReadOnly = false, OpenWorld = false)]
    [Description("Consider again a life event that was ruled out.")]
    public static Task<object> ReopenLifeEvent(
        [Description("The ID of the life event ruled out.")] Guid id,
        ReopenLifeEvent reopen,
        RequestContext<CallToolRequestParams> request, CancellationToken token) =>
        WithId(reopen.Execute(new ReopenLifeEventCommand(Actor(request), id), token));

    [McpServerTool(Name = "withdraw_life_event", ReadOnly = false, OpenWorld = false)]
    [Description("Withdraw a life event recorded by mistake, with its participants and evidence; a union is withdrawn with its end. " +
        "The event remains in history.")]
    public static Task<object> WithdrawLifeEvent(
        [Description("The ID of the life event to withdraw.")] Guid id,
        [Description("Why, in a few words. It is kept in history.")] string reason,
        WithdrawLifeEvent withdraw,
        RequestContext<CallToolRequestParams> request, CancellationToken token) =>
        WithId(withdraw.Execute(new WithdrawLifeEventCommand(Actor(request), id, reason), token));

    [McpServerTool(Name = "record_place", ReadOnly = false, OpenWorld = false)]
    [Description("Record a place life events can refer to. Search for it first. This application looks nothing up: find the official code " +
        "and coordinates yourself in a reliable reference, or leave them out.")]
    public static Task<object> RecordPlace(
        [Description("The place.")] PlaceInput place,
        RecordPlace record,
        RequestContext<CallToolRequestParams> request, CancellationToken token) =>
        WithId(record.Execute(new RecordPlaceCommand(Actor(request), place.ToPlace(Guid.Empty), IsCorrection: false), token));

    [McpServerTool(Name = "correct_place", ReadOnly = false, OpenWorld = false)]
    [Description("Replace the description of a place, by ID, for every life event that refers to it. Give every field again.")]
    public static Task<object> CorrectPlace(
        [Description("The ID of the place to correct.")] Guid id,
        [Description("The place, complete.")] PlaceInput place,
        RecordPlace record,
        RequestContext<CallToolRequestParams> request, CancellationToken token) =>
        WithId(record.Execute(new RecordPlaceCommand(Actor(request), place.ToPlace(id), IsCorrection: true), token));

    [McpServerTool(Name = "record_participant", ReadOnly = false, OpenWorld = false)]
    [Description("Record someone a life event's record names besides the people it is about: witness, godparent, declarant…")]
    public static Task<object> RecordParticipant(
        [Description("The participant.")] ParticipantInput participant,
        RecordParticipant record,
        RequestContext<CallToolRequestParams> request, CancellationToken token) =>
        WithId(record.Execute(new RecordParticipantCommand(Actor(request),
            participant.ToParticipant(Guid.Empty, RecordedReferences.Instance), IsCorrection: false), token));

    [McpServerTool(Name = "correct_participant", ReadOnly = false, OpenWorld = false)]
    [Description("Replace a participant, by ID, for example to match a name to a recorded person. Give every field again.")]
    public static Task<object> CorrectParticipant(
        [Description("The ID of the participant to correct.")] Guid id,
        [Description("The participant, complete.")] ParticipantInput participant,
        RecordParticipant record,
        RequestContext<CallToolRequestParams> request, CancellationToken token) =>
        WithId(record.Execute(new RecordParticipantCommand(Actor(request),
            participant.ToParticipant(id, RecordedReferences.Instance), IsCorrection: true), token));

    [McpServerTool(Name = "withdraw_participant", ReadOnly = false, OpenWorld = false)]
    [Description("Withdraw a participant recorded by mistake. The event remains in history.")]
    public static Task<object> WithdrawParticipant(
        [Description("The ID of the participant to withdraw.")] Guid id,
        [Description("Why, in a few words. It is kept in history.")] string reason,
        WithdrawParticipant withdraw,
        RequestContext<CallToolRequestParams> request, CancellationToken token) =>
        WithId(withdraw.Execute(new WithdrawParticipantCommand(Actor(request), id, reason), token));

    [McpServerTool(Name = "create_source", ReadOnly = false, OpenWorld = false)]
    [Description("Register a source. A kind outside the recommended list is kept and reported in warnings.")]
    public static async Task<object> CreateSource(
        [Description("The source.")] SourceInput source,
        RecordSource record, RequestContext<CallToolRequestParams> request, CancellationToken token)
    {
        var id = Unwrap(await record.Execute(new RecordSourceCommand(Actor(request), source.ToSource(Guid.Empty)), token));
        return new { Id = id, Warnings = Warnings(SourceKindWarning(source.Kind)) };
    }

    [McpServerTool(Name = "attach_evidence", ReadOnly = false, OpenWorld = false)]
    [Description("Link a source to a life event as evidence, for or against it.")]
    public static Task<object> AttachEvidence(
        [Description("The evidence.")] EvidenceInput evidence,
        AttachEvidence attach,
        RequestContext<CallToolRequestParams> request, CancellationToken token) =>
        WithId(attach.Execute(new AttachEvidenceCommand(Actor(request), evidence.ToEvidence(RecordedReferences.Instance)), token));

    [McpServerTool(Name = "withdraw_evidence", ReadOnly = false, OpenWorld = false)]
    [Description("Withdraw evidence attached by mistake. Give the same life event, source, role, aspect and citation.")]
    public static Task<object> WithdrawEvidence(
        [Description("The evidence, as attached.")] EvidenceInput evidence,
        [Description("Why, in a few words. It is kept in history.")] string reason,
        WithdrawEvidence withdraw,
        RequestContext<CallToolRequestParams> request, CancellationToken token) =>
        WithId(withdraw.Execute(new WithdrawEvidenceCommand(Actor(request),
            evidence.ToEvidence(RecordedReferences.Instance).Key(), reason), token));

    [McpServerTool(Name = "record_certainty", ReadOnly = false, OpenWorld = false)]
    [Description("Define a certainty level, or reword one already defined under the same code. Only the account holder " +
        "decides the levels and their meaning: never invent them. Life events keep their certainty code.")]
    public static Task<object> RecordCertainty(
        [Description("The code life events use, such as HYPOTHESE.")] string code,
        [Description("The label shown with a fact.")] string label,
        [Description("What the level means, in the account holder's words.")] string definition,
        [Description("Display order, lowest first.")] int order,
        RecordCertainty record, RequestContext<CallToolRequestParams> request, CancellationToken token) =>
        WithId(record.Execute(new RecordCertaintyCommand(Actor(request), code, label, definition, order), token));

    [McpServerTool(Name = "preserve_documentary_reference", ReadOnly = false, OpenWorld = false)]
    [Description("Record a documentary reference: an external source link, a person cited in a source, a research note, " +
        "a profile reference, or a person a profile describes. A profile is a reference, never a fact.")]
    public static Task<object> PreserveDocumentaryReference(DocumentaryInput reference, PreserveReference preserve,
        RequestContext<CallToolRequestParams> request, CancellationToken token) =>
        WithId(preserve.Execute(new PreserveReferenceCommand(Actor(request), reference), token));

    [McpServerTool(Name = "apply_genealogy_batch", ReadOnly = false, Idempotent = true, OpenWorld = false)]
    [Description("Validate a typed batch of people, places, sources, life events, participants and evidence, and apply it unless " +
        "dryRun is true (the default). Items refer to one another by key, or to what is already recorded by ID. Each item is reported " +
        "as created, unchanged or rejected with its reason, and accepted items may carry a warning; rejected items " +
        "change nothing. Keep the batch key and item keys stable: applying the same batch again creates nothing new.")]
    public static async Task<BatchReport> ApplyBatch(GenealogyBatch batch, ApplyGenealogyBatch apply,
        RequestContext<CallToolRequestParams> request, CancellationToken token,
        [Description("True (the default) to only report what would happen; false to write the accepted items.")] bool dryRun = true) =>
        Unwrap(await apply.Execute(new ApplyGenealogyBatchCommand(Actor(request), batch, dryRun), token));

    [McpServerTool(Name = "start_document_upload", ReadOnly = false, OpenWorld = false)]
    [Description("Request a private one-use ticket for a source document. Give the account holder uploadPage: signed in, they open it within " +
        "15 minutes, on a phone too, and take a photo or choose a PDF, JPEG or PNG. The CLI accepts the ticket as well.")]
    public static async Task<object> StartDocument(
        [Description("The ID of the source the document belongs to.")] Guid sourceId,
        [Description("The title of the document, at most 250 characters.")] string title,
        [Description("Its reference, such as a page or a call number, at most 250 characters.")] string reference,
        StartTransfer start, IOptions<OAuthOptions> addresses, RequestContext<CallToolRequestParams> request, CancellationToken token)
    {
        var ticket = Unwrap(await start.Execute(Actor(request), new DocumentDraft(sourceId, title, reference), token));
        return new { ticket.Ticket, UploadPage = addresses.Value.UploadPage(ticket.Ticket), ticket.ExpiresAt, ticket.MaximumBytes };
    }

    [McpServerTool(Name = "withdraw_document", ReadOnly = false, Destructive = true, OpenWorld = false)]
    [Description("Withdraw a document attached to a source by mistake and erase its file for good. Ask the account holder to confirm first. " +
        "search_genealogy lists the documents of a source.")]
    public static Task<object> WithdrawDocument(
        [Description("The ID of the document.")] Guid id,
        [Description("Why, in a few words. It is kept in history.")] string reason,
        WithdrawDocument withdraw, RequestContext<CallToolRequestParams> request, CancellationToken token) =>
        WithId(withdraw.Execute(new WithdrawDocumentCommand(Actor(request), id, reason), token));

    private static Task<object> SavePerson(Person person, RecordPerson record,
        RequestContext<CallToolRequestParams> request, CancellationToken token) =>
        WithId(record.Execute(new RecordPersonCommand(Actor(request), person, person.Id != Guid.Empty), token));

    private static async Task<SavedLifeEvent> SaveLifeEvent(Guid id, LifeEventInput input, RecordLifeEvent record,
        RequestContext<CallToolRequestParams> request, CancellationToken token) =>
        Unwrap(await record.Execute(new RecordLifeEventCommand(Actor(request),
            input.ToLifeEvent(id, RecordedReferences.Instance), id != Guid.Empty), token));

    /// <summary>Every way someone may be looked for: as shown, with every given name, and with each surname used through a union.</summary>
    private static IEnumerable<string> NamesOf(Person person, IReadOnlyList<string> usedSurnames) =>
        [person.Name, person.CompleteName(), .. usedSurnames.SelectMany(surname =>
            new[] { $"{person.GivenName} {surname}", (person with { Surname = surname }).CompleteName() })];

    private static bool Mentions(string text, string query) => CultureInfo.InvariantCulture.CompareInfo.IndexOf(
        text, query, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0;

    private static string[] Warnings(params string?[] warnings) => [.. warnings.OfType<string>()];

    private static Guid Existing(Guid id, Error error) => id == Guid.Empty ? throw Failure(error) : id;

    private static AccountId Actor(RequestContext<CallToolRequestParams> request) => request.User!.AccountId();
    private static async Task<object> WithId(Task<Result<Guid>> result) => new { Id = Unwrap(await result) };
    private static T Unwrap<T>(Result<T> result) => result.Match(value => value, error => throw Failure(error));
    private static McpException Failure(Error error) => new($"[{error.Code}] {error.Message}");
}
