using Microsoft.Extensions.Caching.Memory;
using Genealogie.Application.Verifications;
using Genealogie.Domain.Results;
using Genealogie.Domain.Verifications;

namespace Genealogie.Infrastructure.Verifications;

/// <summary>
/// Keeps pending verifications in the process memory until they expire. They are lost on restart and not shared
/// between instances, which suits a single-instance deployment.
/// </summary>
public sealed class InMemoryPendingVerificationStore<TPending>(IMemoryCache cache) : IPendingVerificationStore<TPending>
    where TPending : IPendingVerification
{
    public Task Save(TPending pending, CancellationToken cancellationToken)
    {
        cache.Set(KeyOf(pending.Id), pending, pending.Challenge.ExpiresAt);
        return Task.CompletedTask;
    }

    public Task<Maybe<TPending>> Find(VerificationId id, CancellationToken cancellationToken) =>
        Task.FromResult(cache.TryGetValue(KeyOf(id), out TPending? pending) ? Maybe<TPending>.Some(pending!) : Maybe<TPending>.None);

    public Task Remove(VerificationId id, CancellationToken cancellationToken)
    {
        cache.Remove(KeyOf(id));
        return Task.CompletedTask;
    }

    private static string KeyOf(VerificationId id) => $"{typeof(TPending).Name}:{id}";
}
