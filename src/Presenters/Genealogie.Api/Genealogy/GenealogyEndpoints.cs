using System.Security.Claims;
using Genealogie.Api.Authentication;
using Genealogie.Api.Common;
using Genealogie.Application.Genealogy;
using Genealogie.Domain.Genealogy;
using Genealogie.Domain.Results;

namespace Genealogie.Api.Genealogy;

public static class GenealogyEndpoints
{
    public static void MapGenealogyEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var genealogy = endpoints.MapGroup("/api/genealogy").RequireAuthorization();
        genealogy.MapGet("/tree", async (ClaimsPrincipal actor, ReadTree readTree, CancellationToken token) =>
            Results.Ok(await readTree.Execute(new ReadTreeQuery(actor.AccountId()), token)));
        genealogy.MapGet("/documents/{id:guid}", Download);
        genealogy.MapGet("/documents/{ticket:guid}/upload", (Guid ticket, ClaimsPrincipal actor, ReadTransfer read, CancellationToken token) =>
            read.Execute(actor.AccountId(), ticket, token).Respond(Results.Ok));
        genealogy.MapPut("/documents/{ticket:guid}/upload", UploadDocument);
    }

    private static Task<IResult> Download(Guid id, ClaimsPrincipal actor, ReadDocument read, HttpResponse response, CancellationToken token) =>
        read.Execute(actor.AccountId(), id, token).RespondAttachment(response);

    /// <summary>Sends a document to be saved, never displayed: its contents come from outside.</summary>
    internal static Task<IResult> RespondAttachment(this Task<Result<(Document Metadata, byte[] Bytes)>> document, HttpResponse response)
    {
        response.Headers.ContentSecurityPolicy = "sandbox; default-src 'none'; frame-ancestors 'none'";
        return document.Respond(result => Results.File(result.Bytes, result.Metadata.MediaType, result.Metadata.Filename));
    }

    private static async Task<IResult> UploadDocument(Guid ticket, HttpRequest request, ClaimsPrincipal actor,
        ReceiveTransfer receive, CancellationToken token)
    {
        if (request.ContentLength is > DocumentLimits.MaximumBytes or 0)
        {
            return TransferErrors.Size.ToProblem();
        }

        using var buffer = new MemoryStream();
        var chunk = new byte[64 * 1024];
        int length;
        while ((length = await request.Body.ReadAsync(chunk, token)) > 0)
        {
            if (buffer.Length + length > DocumentLimits.MaximumBytes)
            {
                return TransferErrors.Size.ToProblem();
            }
            buffer.Write(chunk, 0, length);
        }
        var filename = Uri.UnescapeDataString(request.Headers["X-Document-Filename"].FirstOrDefault() ?? "");
        return await receive.Execute(actor.AccountId(), ticket, filename, buffer.ToArray(), token).Respond(Results.Ok);
    }
}
