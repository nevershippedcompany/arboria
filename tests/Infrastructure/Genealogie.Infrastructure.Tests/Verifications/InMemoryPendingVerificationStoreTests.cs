using FluentAssertions;
using Microsoft.Extensions.Caching.Memory;
using Genealogie.Domain.Accounts;
using Genealogie.Domain.Verifications;
using Genealogie.Infrastructure.Verifications;

namespace Genealogie.Infrastructure.Tests.Verifications;

public sealed class InMemoryPendingVerificationStoreTests : IDisposable
{
    private readonly MemoryCache cache = new(new MemoryCacheOptions());
    private readonly InMemoryPendingVerificationStore<PendingLogin> store;

    public InMemoryPendingVerificationStoreTests() => store = new InMemoryPendingVerificationStore<PendingLogin>(cache);

    public void Dispose() => cache.Dispose();

    [Fact]
    public async Task A_saved_verification_is_found_by_its_id()
    {
        var pending = NewPendingLogin(DateTimeOffset.UtcNow);
        await store.Save(pending, CancellationToken.None);

        (await store.Find(pending.Id, CancellationToken.None)).ToResult(VerificationErrors.NotFound)
            .Match(found => found, error => throw new InvalidOperationException(error.Message)).Should().Be(pending);
    }

    [Fact]
    public async Task A_removed_verification_is_no_longer_found()
    {
        var pending = NewPendingLogin(DateTimeOffset.UtcNow);
        await store.Save(pending, CancellationToken.None);

        await store.Remove(pending.Id, CancellationToken.None);

        (await store.Find(pending.Id, CancellationToken.None)).HasValue.Should().BeFalse();
    }

    [Fact]
    public async Task An_expired_verification_is_forgotten()
    {
        var pending = NewPendingLogin(DateTimeOffset.UtcNow - OneTimeCodeChallenge.Lifetime - TimeSpan.FromSeconds(1));
        await store.Save(pending, CancellationToken.None);

        (await store.Find(pending.Id, CancellationToken.None)).HasValue.Should().BeFalse();
    }

    private static PendingLogin NewPendingLogin(DateTimeOffset issuedAt) =>
        new(
            new VerificationId(Guid.NewGuid()),
            new AccountId(Guid.NewGuid()),
            OneTimeCodeChallenge.Issue(new RandomOneTimeCodeGenerator().Generate(), issuedAt));
}
