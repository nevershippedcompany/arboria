using Genealogie.Domain.Results;
using Genealogie.Domain.Verifications;

namespace Genealogie.Application.Verifications;

/// <summary>
/// Keeps the operations waiting for a one-time code. They are short-lived and are not business facts, so they
/// are kept apart from the event store.
/// </summary>
public interface IPendingVerificationStore<TPending> where TPending : IPendingVerification
{
    Task Save(TPending pending, CancellationToken cancellationToken);

    Task<Maybe<TPending>> Find(VerificationId id, CancellationToken cancellationToken);

    Task Remove(VerificationId id, CancellationToken cancellationToken);
}
