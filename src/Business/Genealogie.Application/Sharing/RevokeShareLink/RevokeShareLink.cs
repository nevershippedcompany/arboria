using Genealogie.Application.Common;
using Genealogie.Application.EventSourcing;
using Genealogie.Domain.Results;
using Genealogie.Domain.Sharing;

namespace Genealogie.Application.Sharing.RevokeShareLink;

/// <summary>An account holder withdraws one of their links: whoever holds it can no longer read the tree.</summary>
public sealed class RevokeShareLink(IEventStore eventStore, IClock clock)
{
    public async Task<Result> Execute(RevokeShareLinkCommand command, CancellationToken cancellationToken)
    {
        var boundary = ShareLinkProjection.HistoryOf(command.LinkId);
        var history = await eventStore.Read(boundary, cancellationToken);

        return await ShareLinkProjection.Find(history)
            .Bind(link => link.Owner == command.Actor ? Result.Ok(link) : ShareLinkErrors.NotFound)
            .Bind(link => eventStore.Append(
            [new TaggedEvent(new ShareLinkRevoked(link.Id, command.Actor, clock.Now), [ShareLinkProjection.TagOf(link.Id)])],
            new AppendCondition(boundary, history.LastPosition),
            cancellationToken));
    }
}
