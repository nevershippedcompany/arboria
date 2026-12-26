using Genealogie.Application.Common;
using Genealogie.Domain.Accounts;
using Genealogie.Domain.Genealogy;
using Genealogie.Domain.Results;

namespace Genealogie.Application.Genealogy;

public sealed record RecordParticipantCommand(AccountId Actor, Participant Participant, bool IsCorrection);
public sealed class RecordParticipant(GenealogyJournal journal, IClock clock, IIdentifierGenerator identifiers)
{
    public Task<Result<Guid>> Execute(RecordParticipantCommand command, CancellationToken cancellationToken)
    {
        var participant = command.IsCorrection ? command.Participant : command.Participant with { Id = identifiers.NewIdentifier() };
        return journal.Write<Guid>(command.Actor, GenealogyJournal.Participants, (state, _) =>
            command.IsCorrection && (!state.Participants.TryGetValue(participant.Id, out var current)
                || current.LifeEventId != participant.LifeEventId)
                ? GenealogyErrors.MissingParticipant
                : state.CheckParticipant(participant).Map(() => new GenealogyDecision<Guid>(
                    participant.Id, [new ParticipantRecorded(participant, command.Actor, clock.Now)])), cancellationToken);
    }
}

public sealed record WithdrawParticipantCommand(AccountId Actor, Guid Id, string Reason);
public sealed class WithdrawParticipant(GenealogyJournal journal, IClock clock)
{
    public Task<Result<Guid>> Execute(WithdrawParticipantCommand command, CancellationToken cancellationToken) =>
        journal.Write<Guid>(command.Actor, GenealogyJournal.Participants, (state, _) =>
            !state.Participants.ContainsKey(command.Id) ? GenealogyErrors.MissingParticipant
                : string.IsNullOrWhiteSpace(command.Reason) ? GenealogyErrors.MissingReason
                : new GenealogyDecision<Guid>(command.Id,
                    [new ParticipantWithdrawn(command.Id, command.Reason, command.Actor, clock.Now)]), cancellationToken);
}
