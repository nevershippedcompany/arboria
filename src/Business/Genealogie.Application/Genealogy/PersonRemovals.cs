using Genealogie.Application.Common;
using Genealogie.Application.EventSourcing;
using Genealogie.Application.Identification;
using Genealogie.Application.Invitations;
using Genealogie.Domain.Accounts;
using Genealogie.Domain.Genealogy;
using Genealogie.Domain.Results;

namespace Genealogie.Application.Genealogy;

public sealed record WithdrawPersonCommand(AccountId Actor, Guid Id, string Reason);

/// <summary>Withdraws a person recorded by mistake, once nothing refers to them.</summary>
public sealed class WithdrawPerson(IEventStore eventStore, GenealogyJournal journal, IClock clock)
{
    public Task<Result<Guid>> Execute(WithdrawPersonCommand command, CancellationToken cancellationToken) =>
        eventStore.CheckNoAccountIs(command.Actor, command.Id, cancellationToken).Bind(() =>
            journal.Write<Guid>(command.Actor, GenealogyJournal.All, (state, _) =>
                state.CheckWithdrawal(command.Id)
                    .Bind(() => PersonRemovals.CheckReason(command.Reason))
                    .Map(() => new GenealogyDecision<Guid>(command.Id,
                        [new PersonWithdrawn(command.Id, command.Reason, command.Actor, clock.Now)])), cancellationToken));
}

public sealed record MergePeopleCommand(AccountId Actor, Guid KeptId, Guid AbsorbedId, string Reason, bool DryRun);

/// <summary>What a merge does, or would do. The name and note of the absorbed record are not carried over.</summary>
public sealed record MergeReport(bool DryRun, Person Kept, Person Absorbed, int MovedLifeEvents,
    IReadOnlyList<LifeEventDetails> WithdrawnParentages, IReadOnlyList<string> Warnings);

/// <summary>
/// Merges two records of the same person. Facts that disagree remain as candidates; only a parentage that both records
/// had with the same person is withdrawn, its evidence and participants moving to the one that stays.
/// </summary>
public sealed class MergePeople(IEventStore eventStore, GenealogyJournal journal, IClock clock)
{
    public Task<Result<MergeReport>> Execute(MergePeopleCommand command, CancellationToken cancellationToken) =>
        eventStore.CheckNoAccountIs(command.Actor, command.AbsorbedId, cancellationToken).Bind(() =>
            journal.Write<MergeReport>(command.Actor, GenealogyJournal.All, (state, _) =>
                state.CheckMerge(command.KeptId, command.AbsorbedId)
                    .Bind(() => PersonRemovals.CheckReason(command.Reason))
                    .Bind(() => new MergeDecision(state, command, clock.Now).Decide()), cancellationToken));

    private sealed class MergeDecision(GenealogyState state, MergePeopleCommand command, DateTimeOffset now)
    {
        private readonly List<IGenealogyEvent> events = [];

        public Result<GenealogyDecision<MergeReport>> Decide()
        {
            var absorbed = state.People[command.AbsorbedId];
            var moved = state.LifeEventsAbout(command.AbsorbedId).Count();
            Record(new PeopleMerged(command.KeptId, command.AbsorbedId, command.Reason, command.Actor, now));

            var repeated = state.RepeatedParentagesOf(command.KeptId);
            foreach (var (parentage, kept) in repeated)
            {
                Withdraw(parentage, kept);
            }

            return state.CheckAncestryOf(command.KeptId).Map(() => new GenealogyDecision<MergeReport>(
                new MergeReport(command.DryRun, state.People[command.KeptId], absorbed, moved,
                    [.. repeated.Select(pair => pair.Repeated.Details)],
                    [.. state.LifeEventsAbout(command.KeptId).SelectMany(state.ChronologyWarnings).Distinct()]),
                command.DryRun ? [] : events));
        }

        private void Withdraw(LifeEvent repeated, LifeEvent kept)
        {
            var (repeatedId, keptId) = (repeated.Details.Id, kept.Details.Id);
            foreach (var evidence in state.Evidence.Values.Where(evidence => evidence.FactId == repeatedId)
                .Select(evidence => evidence with { FactId = keptId })
                .Where(evidence => !state.Evidence.ContainsKey(evidence.Key())).ToArray())
            {
                Record(new EvidenceAttached(evidence, kept.Details.PersonId, command.Actor, now));
            }
            foreach (var participant in state.Participants.Values.Where(participant => participant.LifeEventId == repeatedId).ToArray())
            {
                Record(new ParticipantRecorded(participant with { LifeEventId = keptId }, command.Actor, now));
            }
            Record(new LifeEventWithdrawn(repeatedId, repeated.Details.PersonId, command.Reason, command.Actor, now));
        }

        // What follows is decided as if this event were already in the journal.
        private void Record(IGenealogyEvent @event)
        {
            @event.Apply(state);
            events.Add(@event);
        }
    }
}

internal static class PersonRemovals
{
    public static Result CheckReason(string reason) =>
        string.IsNullOrWhiteSpace(reason) ? GenealogyErrors.MissingReason : Result.Ok();

    /// <summary>
    /// Refuses to remove the record the holder says is theirs, or one a relative is invited as: moving either to another
    /// record would decide, in their place, who they are and which family they read.
    /// </summary>
    public static async Task<Result> CheckNoAccountIs(this IEventStore eventStore, AccountId owner, Guid personId, CancellationToken cancellationToken)
    {
        var identification = await eventStore.Read(IdentificationProjection.HistoryOf(owner), cancellationToken);
        var invitations = await eventStore.Read(InvitationProjection.SentBy(owner), cancellationToken);
        return IdentificationProjection.Project(identification.Events) == personId ? GenealogyErrors.PersonIsAccountHolder
            : InvitationProjection.Project(invitations.Events).Any(invitation => invitation.PersonId == personId) ? GenealogyErrors.PersonIsInvited
            : Result.Ok();
    }
}
