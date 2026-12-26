using Genealogie.Application.Common;
using Genealogie.Domain.Accounts;
using Genealogie.Domain.Genealogy;
using Genealogie.Domain.Results;

namespace Genealogie.Application.Genealogy;

/// <summary>The recorded life event, with advice on what looks inconsistent in it.</summary>
public sealed record SavedLifeEvent(Guid Id, IReadOnlyList<string> Warnings);

public sealed record RecordLifeEventCommand(AccountId Actor, LifeEvent LifeEvent, bool IsCorrection);
public sealed class RecordLifeEvent(GenealogyJournal journal, IClock clock, IIdentifierGenerator identifiers)
{
    public Task<Result<SavedLifeEvent>> Execute(RecordLifeEventCommand command, CancellationToken cancellationToken)
    {
        var lifeEvent = command.IsCorrection ? command.LifeEvent
            : command.LifeEvent with { Details = command.LifeEvent.Details with { Id = identifiers.NewIdentifier() } };
        return journal.Write<SavedLifeEvent>(command.Actor, GenealogyJournal.LifeEvents, (state, _) =>
        {
            var complete = state.WithUnionPartner(lifeEvent);
            return command.IsCorrection && !IsSameFact(state, complete)
                ? GenealogyErrors.MissingLifeEvent
                : state.CheckLifeEvent(complete).Map(() => new GenealogyDecision<SavedLifeEvent>(
                    new SavedLifeEvent(complete.Details.Id, state.ChronologyWarnings(complete)),
                    [complete.Recorded(command.Actor, clock.Now)]));
        }, cancellationToken);
    }

    private static bool IsSameFact(GenealogyState state, LifeEvent lifeEvent) =>
        state.LifeEvents.TryGetValue(lifeEvent.Details.Id, out var current)
        && current.Kind == lifeEvent.Kind
        && (current.Details.PersonId == lifeEvent.Details.PersonId || lifeEvent.Kind == GenealogyVocabulary.Parentage);
}

public sealed record PreferLifeEventCommand(AccountId Actor, Guid Id);
public sealed class PreferLifeEvent(GenealogyJournal journal, IClock clock)
{
    public Task<Result<Guid>> Execute(PreferLifeEventCommand command, CancellationToken cancellationToken) =>
        journal.DecideOnLifeEvent(command.Actor, command.Id, (state, personId) =>
            !GenealogyVocabulary.LifeEventKind(state.LifeEvents[command.Id].Kind)!.IsUnique ? GenealogyErrors.NotACandidate
                : state.RuledOutLifeEvents.ContainsKey(command.Id) ? GenealogyErrors.RuledOutLifeEvent
                : new LifeEventPreferred(command.Id, personId, command.Actor, clock.Now), cancellationToken);
}

public sealed record RuleOutLifeEventCommand(AccountId Actor, Guid Id, string Reason);
public sealed class RuleOutLifeEvent(GenealogyJournal journal, IClock clock)
{
    public Task<Result<Guid>> Execute(RuleOutLifeEventCommand command, CancellationToken cancellationToken) =>
        journal.DecideOnLifeEvent(command.Actor, command.Id, (state, personId) =>
            string.IsNullOrWhiteSpace(command.Reason) ? GenealogyErrors.MissingReason
                : state.RuledOutLifeEvents.ContainsKey(command.Id) ? GenealogyErrors.RuledOutLifeEvent
                : new LifeEventRuledOut(command.Id, personId, command.Reason, command.Actor, clock.Now), cancellationToken);
}

public sealed record ReopenLifeEventCommand(AccountId Actor, Guid Id);
public sealed class ReopenLifeEvent(GenealogyJournal journal, IClock clock)
{
    public Task<Result<Guid>> Execute(ReopenLifeEventCommand command, CancellationToken cancellationToken) =>
        journal.DecideOnLifeEvent(command.Actor, command.Id, (state, personId) =>
            state.RuledOutLifeEvents.ContainsKey(command.Id)
                ? state.CheckLifeEvent(state.LifeEvents[command.Id]).Map<IGenealogyEvent>(
                    () => new LifeEventReopened(command.Id, personId, command.Actor, clock.Now))
                : GenealogyErrors.NotRuledOutLifeEvent, cancellationToken);
}

public sealed record WithdrawLifeEventCommand(AccountId Actor, Guid Id, string Reason);
public sealed class WithdrawLifeEvent(GenealogyJournal journal, IClock clock)
{
    public Task<Result<Guid>> Execute(WithdrawLifeEventCommand command, CancellationToken cancellationToken) =>
        journal.DecideOnLifeEvent(command.Actor, command.Id, (_, personId) =>
            string.IsNullOrWhiteSpace(command.Reason)
                ? GenealogyErrors.MissingReason
                : new LifeEventWithdrawn(command.Id, personId, command.Reason, command.Actor, clock.Now), cancellationToken);
}

internal static class LifeEventDecisions
{
    internal static Task<Result<Guid>> DecideOnLifeEvent(this GenealogyJournal journal, AccountId owner, Guid id,
        Func<GenealogyState, Guid, Result<IGenealogyEvent>> decide, CancellationToken cancellationToken) =>
        journal.Write<Guid>(owner, GenealogyJournal.LifeEvents, (state, _) =>
            state.LifeEvents.TryGetValue(id, out var lifeEvent)
                ? decide(state, lifeEvent.Details.PersonId).Map(@event => new GenealogyDecision<Guid>(id, [@event]))
                : GenealogyErrors.MissingLifeEvent, cancellationToken);
}
