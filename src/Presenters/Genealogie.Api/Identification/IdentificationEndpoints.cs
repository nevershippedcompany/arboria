using System.Security.Claims;
using Genealogie.Api.Authentication;
using Genealogie.Api.Common;
using Genealogie.Application.Genealogy;
using Genealogie.Application.Identification.GetIdentification;
using Genealogie.Application.Identification.IdentifyAccount;
using Genealogie.Application.Identification.StartTree;
using Genealogie.Application.Identification.WithdrawIdentification;
using Genealogie.Domain.Accounts;
using Genealogie.Domain.Results;

namespace Genealogie.Api.Identification;

/// <summary>Any account holder says which person of their own tree they are.</summary>
public static class IdentificationEndpoints
{
    public static void MapIdentificationEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var person = endpoints.MapGroup("/api/accounts/me/person").RequireAuthorization();
        person.MapGet("", async (ClaimsPrincipal actor, GetIdentification get, CancellationToken token) =>
        {
            var identified = await get.Execute(new GetIdentificationQuery(actor.AccountId()), token);
            return Results.Ok(new IdentificationResponse(identified?.Id, identified?.Name));
        });
        person.MapPut("", (IdentificationRequest request, ClaimsPrincipal actor, IdentifyAccount identify, CancellationToken token) =>
            identify.Execute(new IdentifyAccountCommand(actor.AccountId(), request.PersonId), token)
                .Respond(Results.NoContent));
        person.MapPost("", (StartTreeRequest request, ClaimsPrincipal actor, StartTree start, CancellationToken token) =>
            NameParts.Create(request.GivenName, request.SurnameInUse)
                .Bind(name => start.Execute(new StartTreeCommand(actor.AccountId(), name, request.SurnameAtBirth,
                    request.OtherGivenNames ?? "", request.BirthDate, BirthplaceOf(request.Birthplace)), token))
                .Respond(id => Results.Ok(new StartedTreeResponse(id))));
        person.MapDelete("", (ClaimsPrincipal actor, WithdrawIdentification withdraw, CancellationToken token) =>
            withdraw.Execute(new WithdrawIdentificationCommand(actor.AccountId()), token).Respond(Results.NoContent));
    }

    private static Birthplace? BirthplaceOf(BirthplaceRequest? request) => request switch
    {
        { Commune: { } commune } => new Birthplace("", new Commune(commune.Name, commune.Within, commune.OfficialCode, [],
            commune.Latitude, commune.Longitude)),
        { Wording: { } wording } when !string.IsNullOrWhiteSpace(wording) => new Birthplace(wording.Trim(), null),
        _ => null,
    };
}
