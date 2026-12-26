using System.ComponentModel;
using Genealogie.Application.Common;
using Genealogie.Application.EventSourcing;
using Genealogie.Domain.Accounts;
using Genealogie.Domain.Genealogy;
using Genealogie.Domain.Results;
using static Genealogie.Domain.Genealogy.GenealogyVocabulary;

namespace Genealogie.Application.Genealogy;

public sealed record RecordCertaintyCommand(AccountId Actor, string Code, string Label, string Definition, int Order);

/// <summary>Defines a certainty level, or rewords one already defined under the same code.</summary>
public sealed class RecordCertainty(GenealogyJournal journal, IIdentifierGenerator identifiers, IClock clock)
{
    public Task<Result<Guid>> Execute(RecordCertaintyCommand command, CancellationToken cancellationToken) =>
        journal.Write<Guid>(command.Actor, EventQuery.For<CertaintyRecorded>(), (state, _) =>
        {
            if (string.IsNullOrWhiteSpace(command.Code) || string.IsNullOrWhiteSpace(command.Label)
                || string.IsNullOrWhiteSpace(command.Definition))
            {
                return GenealogyErrors.InvalidCertainty;
            }

            var id = state.Certainties.GetValueOrDefault(command.Code)?.Id ?? identifiers.NewIdentifier();
            var certainty = new Certainty(id, command.Code, command.Label, command.Definition, command.Order);
            return new GenealogyDecision<Guid>(id, [new CertaintyRecorded(certainty, command.Actor, clock.Now)]);
        }, cancellationToken);
}

public sealed record DocumentaryInput(
    [property: Description("One of: " + ReferenceKindCodes + ". See get_genealogy_vocabulary for the fields each needs.")] string Kind,
    [property: Description("The person, for person_source, profile_person and optionally research_note.")] Guid? PersonId = null,
    [property: Description("The source, for source_link, person_source and optionally research_note.")] Guid? SourceId = null,
    [property: Description("The profile_reference a profile_person links to.")] Guid? ProfileId = null,
    [property: Description("The link label, the research note category or the profile title.")] string? Title = null,
    [property: Description("The research note text, or an optional note.")] string? Content = null,
    [property: Description("For research_note only, one of: " + ResearchNoteStatusCodes + ".")] string? Status = null,
    [property: Description("The http(s) URL of a source_link, or the reference of a profile_reference.")] string? Reference = null);

public sealed record PreserveReferenceCommand(AccountId Actor, DocumentaryInput Input);

/// <summary>The kinds documentary records are stored under in the journal: they must never change.</summary>
internal static class StoredReferenceKinds
{
    public const string SourceLink = "source_links";
    public const string PersonSource = "person_sources";
    public const string ResearchNote = "research_notes";
    public const string ProfileReference = "profile_reference";
    public const string ProfilePerson = "profile_person";
}

public sealed class PreserveReference(GenealogyJournal journal, IIdentifierGenerator identifiers, IClock clock)
{
    public Task<Result<Guid>> Execute(PreserveReferenceCommand command, CancellationToken cancellationToken) =>
        journal.Write(command.Actor, GenealogyJournal.References, (state, _) =>
            Prepare(command.Input, state).Map(record => new GenealogyDecision<Guid>(record.Id,
                [new DocumentaryRecordPreserved(record, command.Actor, clock.Now)])), cancellationToken);

    private Result<DocumentaryRecord> Prepare(DocumentaryInput input, GenealogyState state)
    {
        return input.PersonId is { } person && !state.People.ContainsKey(person)
            ? (Result<DocumentaryRecord>)GenealogyErrors.MissingPerson
            : input.SourceId is { } source && !state.Sources.ContainsKey(source)
            ? GenealogyErrors.MissingSource
            : input.Kind switch
            {
                GenealogyVocabulary.SourceLink when input.SourceId is not null && !string.IsNullOrWhiteSpace(input.Title)
                    && Uri.TryCreate(input.Reference, UriKind.Absolute, out var link) && link.Scheme is "http" or "https" =>
                    Record(StoredReferenceKinds.SourceLink, new() { ["label"] = input.Title, ["url"] = input.Reference }),
                GenealogyVocabulary.PersonSource when input.PersonId is not null && input.SourceId is not null =>
                    Record(StoredReferenceKinds.PersonSource, new() { ["note"] = input.Content ?? "" }),
                GenealogyVocabulary.ResearchNote when !string.IsNullOrWhiteSpace(input.Title) && !string.IsNullOrWhiteSpace(input.Content)
                    && ResearchNoteStatuses.Allows(input.Status) =>
                    Record(StoredReferenceKinds.ResearchNote, new() { ["category"] = input.Title, ["content"] = input.Content, ["status"] = input.Status }),
                GenealogyVocabulary.ProfileReference when !string.IsNullOrWhiteSpace(input.Title) && !string.IsNullOrWhiteSpace(input.Reference) =>
                    Record(StoredReferenceKinds.ProfileReference, new() { ["title"] = input.Title, ["reference"] = input.Reference, ["note"] = input.Content }),
                GenealogyVocabulary.ProfilePerson when input.PersonId is not null && input.ProfileId is { } profile
                    && state.References.GetValueOrDefault(profile)?.Kind == StoredReferenceKinds.ProfileReference =>
                    Record(StoredReferenceKinds.ProfilePerson, new() { ["note"] = input.Content ?? "" }),
                _ => GenealogyErrors.InvalidReference,
            };

        DocumentaryRecord Record(string kind, Dictionary<string, string?> fields) =>
            new(identifiers.NewIdentifier(), kind, input.PersonId, input.SourceId, input.ProfileId, fields);
    }
}
