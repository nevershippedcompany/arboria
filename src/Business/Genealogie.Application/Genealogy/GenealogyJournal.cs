using Genealogie.Application.EventSourcing;
using Genealogie.Domain.Accounts;
using Genealogie.Domain.Genealogy;
using Genealogie.Domain.Results;

namespace Genealogie.Application.Genealogy;

/// <summary>
/// The trees, one per account. Every access names the owner of the tree, and only the events of that tree are read or
/// guarded against: nothing here can reach the tree of someone else.
/// </summary>
public sealed class GenealogyJournal(IEventStore events)
{
    private static readonly Type[] LifeEventTypes =
        [typeof(BirthRecorded), typeof(BaptismRecorded), typeof(DeathRecorded), typeof(BurialRecorded),
         typeof(CremationRecorded), typeof(BurialTransferred), typeof(ParentageRecorded),
         typeof(AdoptionRecorded), typeof(SiblingRecorded), typeof(UnionRecorded), typeof(UnionEnded), typeof(MoveRecorded),
         typeof(ResidenceRecorded), typeof(OccupationRecorded), typeof(NameVariantRecorded), typeof(OtherLifeEventRecorded),
         typeof(LifeEventPreferred), typeof(LifeEventRuledOut), typeof(LifeEventReopened), typeof(LifeEventWithdrawn)];

    private static readonly Type[] PersonRemovalTypes = [typeof(PersonWithdrawn), typeof(PeopleMerged)];

    internal static readonly EventQuery All = new(
        [.. LifeEventTypes, .. PersonRemovalTypes, typeof(PersonRecorded), typeof(PlaceRecorded), typeof(ParticipantRecorded), typeof(ParticipantWithdrawn),
         typeof(SourceRecorded), typeof(EvidenceAttached), typeof(EvidenceWithdrawn), typeof(CertaintyRecorded),
         typeof(DocumentaryRecordPreserved), typeof(DocumentAttached), typeof(DocumentWithdrawn)], []);

    internal static readonly EventQuery People = new([typeof(PersonRecorded), .. PersonRemovalTypes], []);

    // Places are never removed, so a decision that found one cannot be invalidated. A person found may have left since.
    internal static readonly EventQuery LifeEvents = new([.. LifeEventTypes, .. PersonRemovalTypes, typeof(CertaintyRecorded)], []);

    internal static readonly EventQuery Participants = new(
        [typeof(ParticipantRecorded), typeof(ParticipantWithdrawn), typeof(LifeEventWithdrawn), .. PersonRemovalTypes], []);

    internal static readonly EventQuery References = new([typeof(DocumentaryRecordPreserved), .. PersonRemovalTypes], []);

    internal static readonly EventQuery Evidence = new(
        [typeof(EvidenceAttached), typeof(EvidenceWithdrawn), typeof(LifeEventWithdrawn)], []);

    internal async Task<(GenealogyState State, EventHistory History)> Read(AccountId owner, CancellationToken cancellationToken)
    {
        var history = await events.Read(Within(owner, All), cancellationToken);
        // Only the holder defines the certainty levels: a new tree has none.
        var state = new GenealogyState();
        foreach (var entry in history.Entries)
        {
            ((IGenealogyEvent)entry.Event).Apply(state);
        }
        return (state, history);
    }

    internal async Task<Result<T>> Write<T>(
        AccountId owner,
        EventQuery kinds,
        Func<GenealogyState, EventHistory, Result<GenealogyDecision<T>>> decide,
        CancellationToken cancellationToken)
    {
        var boundary = Within(owner, kinds);
        for (var attempt = 0; attempt < 8; attempt++)
        {
            var (state, history) = await Read(owner, cancellationToken);
            var outcome = await decide(state, history).Bind(async decision =>
            {
                if (decision.Events.Count == 0)
                {
                    return Result.Ok(decision.Value);
                }

                var after = history.Entries.LastOrDefault(entry => boundary.Matches(entry.Event.GetType(), entry.Tags))?.Position;
                var appended = await events.Append(
                    [.. decision.Events.Select(@event => new TaggedEvent(@event, [GenealogyTags.TreeOf(owner)])), .. decision.Alongside],
                    new AppendCondition(boundary, after), cancellationToken);
                return appended.Map(() => decision.Value);
            });

            if (outcome.IsSuccess || outcome.Error != EventStoreErrors.ConcurrentChange)
            {
                return outcome;
            }
        }
        return EventStoreErrors.ConcurrentChange;
    }

    private static EventQuery Within(AccountId owner, EventQuery query) => query with { Tags = [GenealogyTags.TreeOf(owner)] };
}

internal sealed record GenealogyDecision<T>(T Value, IReadOnlyCollection<IGenealogyEvent> Events)
{
    /// <summary>What was decided at the same time outside the tree, and must be recorded with it or not at all.</summary>
    public IReadOnlyCollection<TaggedEvent> Alongside { get; init; } = [];
}
