using Genealogie.Application.Genealogy;

namespace Genealogie.Api.Genealogy;

/// <summary>The browser searches communes through the API, so that the public directory never sees who is searching.</summary>
public static class CommuneEndpoints
{
    public const string SearchRateLimit = "commune-search";

    public static void MapCommuneEndpoints(this IEndpointRouteBuilder endpoints) =>
        endpoints.MapGet("/api/communes", async (string? search, SearchCommunes useCase, CancellationToken token) =>
                Results.Ok(await useCase.Execute(new SearchCommunesQuery(search ?? ""), token)))
            .RequireAuthorization()
            .RequireRateLimiting(SearchRateLimit);
}
