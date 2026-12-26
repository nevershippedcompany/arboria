using Genealogie.Application.Common;
using Genealogie.Domain.Accounts;
using Genealogie.Domain.Genealogy;
using Genealogie.Domain.Results;

namespace Genealogie.Application.Genealogy;

public sealed record AttachEvidenceCommand(AccountId Actor, Evidence Evidence);
public sealed class AttachEvidence(GenealogyJournal journal, IClock clock)
{
    public Task<Result<Guid>> Execute(AttachEvidenceCommand command, CancellationToken cancellationToken) =>
        journal.Write<Guid>(command.Actor, GenealogyJournal.Evidence, (state, _) =>
            state.CheckEvidence(command.Evidence).Map(() => new GenealogyDecision<Guid>(command.Evidence.FactId,
                [new EvidenceAttached(command.Evidence, state.LifeEvents[command.Evidence.FactId].Details.PersonId,
                    command.Actor, clock.Now)])), cancellationToken);
}

public sealed record WithdrawEvidenceCommand(AccountId Actor, EvidenceKey Evidence, string Reason);
public sealed class WithdrawEvidence(GenealogyJournal journal, IClock clock)
{
    public Task<Result<Guid>> Execute(WithdrawEvidenceCommand command, CancellationToken cancellationToken) =>
        journal.Write<Guid>(command.Actor, GenealogyJournal.Evidence, (state, _) =>
            !state.Evidence.TryGetValue(command.Evidence, out var evidence)
                || !state.LifeEvents.TryGetValue(evidence.FactId, out var lifeEvent) ? GenealogyErrors.MissingEvidence
                : string.IsNullOrWhiteSpace(command.Reason) ? GenealogyErrors.MissingReason
                : new GenealogyDecision<Guid>(evidence.FactId,
                    [new EvidenceWithdrawn(evidence, lifeEvent.Details.PersonId, command.Reason, command.Actor, clock.Now)]), cancellationToken);
}
