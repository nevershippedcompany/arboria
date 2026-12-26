using Genealogie.Application.EventSourcing;
using Genealogie.Domain.Accounts;
using Genealogie.Domain.Sharing;

namespace Genealogie.Application.Sharing.ListShareLinks;

/// <summary>The links an account holder has in use, in the order they were created.</summary>
public sealed class ListShareLinks(IEventStore eventStore)
{
    public async Task<IReadOnlyList<ShareLink>> Execute(AccountId owner, CancellationToken cancellationToken) =>
        [.. ShareLinkProjection.Project((await eventStore.Read(ShareLinkProjection.HistoryOfAll, cancellationToken)).Events)
            .Where(link => link.Owner == owner)];
}
