using Genealogie.Application.Common;
using Genealogie.Application.EventSourcing;
using Genealogie.Domain.Results;
using Genealogie.Domain.Sharing;

namespace Genealogie.Application.Sharing.CreateShareLink;

/// <summary>A new link and its key, which is known at this moment only.</summary>
public sealed record CreatedShareLink(ShareLink Link, ShareLinkKey Key);

/// <summary>An account holder opens the tree, for reading, to whoever they give a link to.</summary>
public sealed class CreateShareLink(IEventStore eventStore, IShareLinkSecrets secrets, IIdentifierGenerator identifiers, IClock clock)
{
    public Task<Result<CreatedShareLink>> Execute(CreateShareLinkCommand command, CancellationToken cancellationToken)
    {
        var key = new ShareLinkKey(new ShareLinkId(identifiers.NewIdentifier()), secrets.Generate());
        var created = new ShareLinkCreated(key.LinkId, command.Label, secrets.Fingerprint(key.Secret), command.Actor, clock.Now);

        return eventStore
            .Append(
                [new TaggedEvent(created, [ShareLinkProjection.TagOf(key.LinkId)])],
                new AppendCondition(ShareLinkProjection.HistoryOf(key.LinkId), After: null),
                cancellationToken)
            .Map(() => new CreatedShareLink(ShareLinkProjection.From(created), key));
    }
}
