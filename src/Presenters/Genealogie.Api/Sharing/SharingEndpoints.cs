using System.Security.Claims;
using Genealogie.Api.Authentication;
using Genealogie.Api.Common;
using Genealogie.Api.Genealogy;
using Genealogie.Api.OAuth;
using Genealogie.Application.Genealogy;
using Genealogie.Application.Sharing.CreateShareLink;
using Genealogie.Application.Sharing.ListShareLinks;
using Genealogie.Application.Sharing.OpenShareLink;
using Genealogie.Application.Sharing.RevokeShareLink;
using Genealogie.Domain.Results;
using Genealogie.Domain.Sharing;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace Genealogie.Api.Sharing;

/// <summary>Account holders manage the links to their own tree; whoever holds one reads that tree with its key, without an account.</summary>
public static class SharingEndpoints
{
    /// <summary>Carries the key of a link: in an address, it would end up in the logs of every proxy.</summary>
    public const string KeyHeader = "X-Share-Key";

    public static void MapSharingEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var links = endpoints.MapGroup("/api/share-links").RequireAuthorization();
        links.MapGet("", async (ClaimsPrincipal actor, ListShareLinks list, CancellationToken token) =>
            Results.Ok((await list.Execute(actor.AccountId(), token)).Select(ToResponse)));
        links.MapPost("", Create);
        links.MapDelete("/{id:guid}", (Guid id, ClaimsPrincipal actor, RevokeShareLink revoke, CancellationToken token) =>
            revoke.Execute(new RevokeShareLinkCommand(actor.AccountId(), new ShareLinkId(id)), token).Respond(Results.NoContent));

        // Read-only by construction: nothing else accepts the key of a link.
        var shared = endpoints.MapGroup("/api/shared").AllowAnonymous();
        shared.MapGet("/tree", ReadSharedTree);
        shared.MapGet("/documents/{id:guid}", DownloadSharedDocument);
    }

    private static Task<IResult> Create(ShareLinkRequest request, ClaimsPrincipal actor, CreateShareLink create,
        IOptions<OAuthOptions> addresses, CancellationToken token) =>
        ShareLinkLabel.Create(request.Label)
            .Bind(label => create.Execute(new CreateShareLinkCommand(actor.AccountId(), label), token))
            .Respond(created => Results.Ok(
                new CreatedShareLinkResponse(ToResponse(created.Link), addresses.Value.SharedTreePage(created.Key))));

    // A link shows everything its owner reads, living people, notes and private sources included.
    private static Task<IResult> ReadSharedTree([FromHeader(Name = KeyHeader)] string? key, OpenShareLink open,
        ReadTree read, CancellationToken token) =>
        Open(key, open, token)
            .Map(link => read.Execute(new ReadTreeQuery(link.Owner), token))
            .Respond(Results.Ok);

    private static Task<IResult> DownloadSharedDocument(Guid id, [FromHeader(Name = KeyHeader)] string? key, OpenShareLink open,
        ReadDocument read, HttpResponse response, CancellationToken token) =>
        Open(key, open, token)
            .Bind(link => read.Execute(link.Owner, id, token))
            .RespondAttachment(response);

    private static Task<Result<ShareLink>> Open(string? key, OpenShareLink open, CancellationToken token) =>
        ShareLinkKey.Create(key).Bind(parsed => open.Execute(new OpenShareLinkQuery(parsed), token));

    private static ShareLinkResponse ToResponse(ShareLink link) => new(link.Id.Value, link.Label.Value, link.CreatedAt);
}
