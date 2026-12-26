using Genealogie.Application.EventSourcing;
using Genealogie.Domain;
using Genealogie.Domain.Results;
using Genealogie.Domain.Sharing;

namespace Genealogie.Application.Sharing;

/// <summary>Rebuilds the links in use from the events that concern them.</summary>
public static class ShareLinkProjection
{
    public static readonly EventQuery HistoryOfAll = new([typeof(ShareLinkCreated), typeof(ShareLinkRevoked)], []);

    public static Tag TagOf(ShareLinkId id) => new("share-link", id.ToString());

    public static EventQuery HistoryOf(ShareLinkId id) => HistoryOfAll with { Tags = [TagOf(id)] };

    public static IReadOnlyList<ShareLink> Project(IReadOnlyList<IDomainEvent> history)
    {
        var revoked = history.OfType<ShareLinkRevoked>().Select(revocation => revocation.LinkId).ToHashSet();
        return [.. history.OfType<ShareLinkCreated>().Where(created => !revoked.Contains(created.LinkId)).Select(From)];
    }

    public static Result<ShareLink> Find(EventHistory history) =>
        Project(history.Events).FirstOrNone().ToResult(ShareLinkErrors.NotFound);

    public static ShareLink From(ShareLinkCreated created) =>
        new(created.LinkId, created.InitiatedBy, created.Label, created.SecretFingerprint, created.OccurredAt);
}
