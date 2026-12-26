using Genealogie.Application.EventSourcing;
using Genealogie.Domain.Results;
using Genealogie.Domain.Sharing;

namespace Genealogie.Application.Sharing.OpenShareLink;

/// <summary>Someone presents the key of a link: it opens the tree as long as the link is in use.</summary>
public sealed class OpenShareLink(IEventStore eventStore, IShareLinkSecrets secrets)
{
    public async Task<Result<ShareLink>> Execute(OpenShareLinkQuery query, CancellationToken cancellationToken) =>
        ShareLinkProjection.Find(await eventStore.Read(ShareLinkProjection.HistoryOf(query.Key.LinkId), cancellationToken))
            .Bind(link => secrets.Matches(query.Key.Secret, link.SecretFingerprint)
                ? Result.Ok(link)
                : ShareLinkErrors.NotFound);
}
