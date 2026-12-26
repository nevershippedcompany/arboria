using System.ComponentModel;
using System.Security.Cryptography;
using System.Text;
using Genealogie.Application.Common;
using Genealogie.Domain.Accounts;
using Genealogie.Domain.Genealogy;
using Genealogie.Domain.Results;
using static Genealogie.Domain.Genealogy.GenealogyVocabulary;

namespace Genealogie.Application.Genealogy;

/// <summary>How the parts of a name are explained to an assistant, wherever it gives one.</summary>
public static class PersonNameHelp
{
    public const string Name = "The name as recorded, for a group or a name whose parts are unknown. " +
        "Otherwise leave it empty: givenName and surname make the name shown.";
    public const string GivenName = "The given name in use, only one, such as Jean. Empty when unknown.";
    public const string OtherGivenNames = "The other given names, in order, separated by spaces.";
    public const string Surname = "The surname at birth, with its particle, spelled the same way for the whole family. Empty when unknown. " +
        "A surname used through a marriage belongs to the union.";
}

/// <summary>A person of a batch. Its key names it for the other items of the batch.</summary>
public sealed record BatchPerson(
    [property: Description("Stable key of this person within the batch, at most 100 characters.")] string Key,
    [property: Description(PersonNameHelp.Name)] string Name,
    [property: Description("One of: " + RecordKindCodes + ".")] string RecordKind,
    [property: Description("One of: " + PrivacyCodes + ".")] string Privacy,
    [property: Description("Optional note.")] string Note = "",
    [property: Description(PersonNameHelp.GivenName)] string GivenName = "",
    [property: Description(PersonNameHelp.OtherGivenNames)] string OtherGivenNames = "",
    [property: Description(PersonNameHelp.Surname)] string Surname = "");

public sealed record BatchPlace(
    [property: Description("Stable key of this place within the batch.")] string Key,
    [property: Description("The place. Leave it out of the batch and use its ID when it is already recorded.")] PlaceInput Place);

public sealed record BatchSource(
    [property: Description("Stable key of this source within the batch.")] string Key,
    [property: Description("The source.")] SourceInput Source);

public sealed record BatchLifeEvent(
    [property: Description("Stable key of this life event within the batch.")] string Key,
    [property: Description("The life event.")] LifeEventInput LifeEvent);

public sealed record BatchParticipant(
    [property: Description("Stable key of this participant within the batch.")] string Key,
    [property: Description("The participant.")] ParticipantInput Participant);

public sealed record BatchEvidence(
    [property: Description("Stable key of this evidence within the batch.")] string Key,
    [property: Description("The evidence.")] EvidenceInput Evidence);

/// <summary>
/// Typed genealogy records submitted together. The batch key and each item key identify the records they create,
/// so the same batch can be applied again without duplicating anything.
/// </summary>
public sealed record GenealogyBatch(
    [property: Description("Stable key of the batch, at most 100 characters. Reuse it to apply the same batch again.")] string BatchKey,
    [property: Description("People to record.")] IReadOnlyList<BatchPerson>? People = null,
    [property: Description("Places to record.")] IReadOnlyList<BatchPlace>? Places = null,
    [property: Description("Sources to record.")] IReadOnlyList<BatchSource>? Sources = null,
    [property: Description("Life events to record. Put a union before its end.")] IReadOnlyList<BatchLifeEvent>? LifeEvents = null,
    [property: Description("Participants of life events to record.")] IReadOnlyList<BatchParticipant>? Participants = null,
    [property: Description("Evidence to attach to life events.")] IReadOnlyList<BatchEvidence>? Evidence = null);

public static class BatchOutcome
{
    public const string Created = "created";
    public const string Unchanged = "unchanged";
    public const string Rejected = "rejected";
}

/// <summary>The outcome of one item. A warning is advice on an accepted item, such as an unusual predicate.</summary>
public sealed record BatchItemReport(string Kind, string Key, string Outcome, Guid Id, string? Error = null, string? Message = null,
    string? Warning = null);

public sealed record BatchReport(bool DryRun, int Created, int Unchanged, int Rejected, IReadOnlyList<BatchItemReport> Items);

public sealed record ApplyGenealogyBatchCommand(AccountId Actor, GenealogyBatch Batch, bool DryRun);

/// <summary>
/// Validates every item of a batch against the journal and the items before it, then, unless it is a dry run,
/// appends the accepted ones at once. Rejected items are reported with their reason and change nothing.
/// </summary>
public sealed class ApplyGenealogyBatch(GenealogyJournal journal, IClock clock)
{
    public const int MaximumItems = 500;
    private const int MaximumKeyLength = 100;

    public Task<Result<BatchReport>> Execute(ApplyGenealogyBatchCommand command, CancellationToken cancellationToken)
    {
        var batch = command.Batch;
        return IsWellFormed(batch)
            ? journal.Write<BatchReport>(command.Actor, GenealogyJournal.All, (state, _) =>
            {
                var decision = new BatchDecision(batch.BatchKey, state, command.Actor, clock.Now);
                foreach (var person in batch.People ?? [])
                {
                    decision.Person(person);
                }
                foreach (var place in batch.Places ?? [])
                {
                    decision.Place(place);
                }
                foreach (var source in batch.Sources ?? [])
                {
                    decision.Source(source);
                }
                foreach (var lifeEvent in batch.LifeEvents ?? [])
                {
                    decision.LifeEvent(lifeEvent);
                }
                foreach (var participant in batch.Participants ?? [])
                {
                    decision.Participant(participant);
                }
                foreach (var evidence in batch.Evidence ?? [])
                {
                    decision.Evidence(evidence);
                }

                return new GenealogyDecision<BatchReport>(decision.Report(command.DryRun), command.DryRun ? [] : decision.Events);
            }, cancellationToken)
            : Task.FromResult(Result<BatchReport>.Fail(GenealogyErrors.InvalidBatch));
    }

    private static bool IsWellFormed(GenealogyBatch batch)
    {
        string[][] keys =
        [
            [.. (batch.People ?? []).Select(item => item.Key)],
            [.. (batch.Places ?? []).Select(item => item.Key)],
            [.. (batch.Sources ?? []).Select(item => item.Key)],
            [.. (batch.LifeEvents ?? []).Select(item => item.Key)],
            [.. (batch.Participants ?? []).Select(item => item.Key)],
            [.. (batch.Evidence ?? []).Select(item => item.Key)],
        ];
        return IsKey(batch.BatchKey)
            && keys.Sum(kind => kind.Length) is > 0 and <= MaximumItems
            && keys.All(kind => kind.All(IsKey) && kind.Distinct(StringComparer.Ordinal).Count() == kind.Length);
    }

    private static bool IsKey(string? key) => !string.IsNullOrWhiteSpace(key) && key.Length <= MaximumKeyLength;

    private sealed class BatchDecision(string batchKey, GenealogyState state, AccountId actor, DateTimeOffset now) : IReferences
    {
        private readonly List<BatchItemReport> items = [];

        public List<IGenealogyEvent> Events { get; } = [];

        public void Person(BatchPerson item)
        {
            var id = IdOf("person", item.Key);
            if (state.MergedPeople.TryGetValue(id, out var survivor))
            {
                // Recording it again would bring back the duplicate.
                items.Add(new BatchItemReport("person", item.Key, BatchOutcome.Unchanged, survivor));
                return;
            }

            var person = new Person(id, item.Name, item.RecordKind, item.Privacy, item.Note,
                item.GivenName, item.OtherGivenNames, item.Surname).WithNameFromParts();
            Decide("person", item.Key, person.Id,
                state.People.TryGetValue(person.Id, out var recorded) ? recorded == person : null,
                () => GenealogyState.CheckPerson(person),
                () => new PersonRecorded(person, actor, now));
        }

        public void Place(BatchPlace item)
        {
            var place = item.Place.ToPlace(IdOf("place", item.Key));
            Decide("place", item.Key, place.Id,
                state.Places.TryGetValue(place.Id, out var recorded) ? recorded == place : null,
                () => state.CheckPlace(place),
                () => new PlaceRecorded(place, actor, now));
        }

        public void Source(BatchSource item)
        {
            var source = item.Source.ToSource(IdOf("source", item.Key));
            Decide("source", item.Key, source.Id,
                state.Sources.TryGetValue(source.Id, out var recorded) ? recorded == source : null,
                () => GenealogyState.CheckSource(source),
                () => new SourceRecorded(source, actor, now), () => SourceKindWarning(source.Kind));
        }

        public void LifeEvent(BatchLifeEvent item)
        {
            var lifeEvent = state.WithUnionPartner(item.LifeEvent.ToLifeEvent(IdOf("life_event", item.Key), this));
            Decide("life_event", item.Key, lifeEvent.Details.Id,
                state.LifeEvents.TryGetValue(lifeEvent.Details.Id, out var recorded)
                    ? recorded.Kind == lifeEvent.Kind && recorded.Details.IsSameAs(lifeEvent.Details) : null,
                () => state.CheckLifeEvent(lifeEvent),
                () => lifeEvent.Recorded(actor, now),
                () => state.ChronologyWarnings(lifeEvent) is { Count: > 0 } warnings ? string.Join(" ", warnings) : null);
        }

        public void Participant(BatchParticipant item)
        {
            var participant = item.Participant.ToParticipant(IdOf("participant", item.Key), this);
            Decide("participant", item.Key, participant.Id,
                state.Participants.TryGetValue(participant.Id, out var recorded) ? recorded == participant : null,
                () => state.CheckParticipant(participant),
                () => new ParticipantRecorded(participant, actor, now));
        }

        public void Evidence(BatchEvidence item)
        {
            var evidence = item.Evidence.ToEvidence(this);
            Decide("evidence", item.Key, evidence.FactId,
                state.Evidence.TryGetValue(evidence.Key(), out var recorded) ? recorded == evidence : null,
                () => state.CheckEvidence(evidence),
                () => new EvidenceAttached(evidence, state.LifeEvents[evidence.FactId].Details.PersonId, actor, now));
        }

        Guid IReferences.Person(string reference)
        {
            var id = Reference("person", reference);
            return state.MergedPeople.GetValueOrDefault(id, id);
        }

        Guid IReferences.Place(string reference) => Reference("place", reference);
        Guid IReferences.Source(string reference) => Reference("source", reference);
        Guid IReferences.LifeEvent(string reference) => Reference("life_event", reference);

        public BatchReport Report(bool dryRun) => new(dryRun,
            items.Count(item => item.Outcome == BatchOutcome.Created),
            items.Count(item => item.Outcome == BatchOutcome.Unchanged),
            items.Count(item => item.Outcome == BatchOutcome.Rejected),
            items);

        // alreadyIdentical: whether the record this item creates exists and is identical, or null when it does not exist.
        private void Decide(string kind, string key, Guid id, bool? alreadyIdentical, Func<Result> check, Func<IGenealogyEvent> recorded,
            Func<string?>? advise = null)
        {
            var warning = alreadyIdentical is null ? null : advise?.Invoke();
            if (alreadyIdentical is { } identical)
            {
                items.Add(identical
                    ? new BatchItemReport(kind, key, BatchOutcome.Unchanged, id, Warning: warning)
                    : Rejection(kind, key, id, GenealogyErrors.BatchConflict));
                return;
            }

            var outcome = check();
            if (outcome.IsFailure)
            {
                items.Add(Rejection(kind, key, id, outcome.Error));
                return;
            }

            warning = advise?.Invoke();
            // Later items are decided against this one, as if it were already in the journal.
            var @event = recorded();
            @event.Apply(state);
            Events.Add(@event);
            items.Add(new BatchItemReport(kind, key, BatchOutcome.Created, id, Warning: warning));
        }

        private static BatchItemReport Rejection(string kind, string key, Guid id, Error error) =>
            new(kind, key, BatchOutcome.Rejected, id, error.Code, error.Message);

        private Guid Reference(string kind, string reference) => Guid.TryParse(reference, out var id) ? id : IdOf(kind, reference);

        /// <summary>The same batch key and item key always give the same ID within a tree, which is what makes a batch idempotent.</summary>
        private Guid IdOf(string kind, string key)
        {
            // Batches applied before each account had its own tree gave IDs without the account: they keep naming what they created.
            var shared = Hash($"genealogie-batch\n{batchKey}\n{kind}\n{key}");
            return IsRecorded(shared) ? shared : Hash($"genealogie-batch\n{actor}\n{batchKey}\n{kind}\n{key}");
        }

        private bool IsRecorded(Guid id) =>
            state.People.ContainsKey(id) || state.MergedPeople.ContainsKey(id) || state.Places.ContainsKey(id) || state.Sources.ContainsKey(id)
            || state.LifeEvents.ContainsKey(id) || state.Participants.ContainsKey(id);

        private static Guid Hash(string text) => new(SHA256.HashData(Encoding.UTF8.GetBytes(text)).AsSpan(0, 16));
    }
}
