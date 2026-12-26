using System.Security.Claims;
using Genealogie.Api.Authentication;
using Genealogie.Api.Common;
using Genealogie.Api.OAuth;
using Genealogie.Application.Invitations.AcceptInvitation;
using Genealogie.Application.Invitations.EmailInvitation;
using Genealogie.Application.Invitations.InviteRelative;
using Genealogie.Application.Invitations.ListReceivedInvitations;
using Genealogie.Application.Invitations.ListSentInvitations;
using Genealogie.Application.Invitations.ReadFamilyTree;
using Genealogie.Application.Invitations.WithdrawInvitation;
using Genealogie.Domain.Accounts;
using Genealogie.Domain.Invitations;
using Genealogie.Domain.Results;
using Microsoft.Extensions.Options;

namespace Genealogie.Api.Invitations;

/// <summary>Account holders invite the people of their tree, who read the part about their family with their own account.</summary>
public static class InvitationEndpoints
{
    public static void MapInvitationEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var sent = endpoints.MapGroup("/api/invitations").RequireAuthorization();
        sent.MapGet("", async (ClaimsPrincipal actor, ListSentInvitations list, IOptions<OAuthOptions> addresses, CancellationToken token) =>
            Results.Ok((await list.Execute(actor.AccountId(), token)).Select(invitation => ToResponse(invitation, addresses.Value))));
        sent.MapPost("", Invite);
        // Apart from the creation, so that an email that cannot leave never loses the invitation.
        sent.MapPost("/{id:guid}/email", (Guid id, ClaimsPrincipal actor, EmailInvitation send, IOptions<OAuthOptions> addresses, CancellationToken token) =>
            send.Execute(new EmailInvitationCommand(actor.AccountId(), new InvitationId(id), new Uri(addresses.Value.InvitationPage)), token)
                .Respond(Results.NoContent));
        sent.MapDelete("/{id:guid}", (Guid id, ClaimsPrincipal actor, WithdrawInvitation withdraw, CancellationToken token) =>
            withdraw.Execute(new WithdrawInvitationCommand(actor.AccountId(), new InvitationId(id)), token).Respond(Results.NoContent));

        var received = endpoints.MapGroup("/api/received-invitations").RequireAuthorization();
        received.MapGet("", (ClaimsPrincipal actor, ListReceivedInvitations list, CancellationToken token) =>
            list.Execute(actor.AccountId(), token).Respond(invitations => Results.Ok(invitations.Select(ToResponse))));
        received.MapPut("/{id:guid}/acceptance", (Guid id, ClaimsPrincipal actor, AcceptInvitation accept, CancellationToken token) =>
            accept.Execute(new AcceptInvitationCommand(actor.AccountId(), new InvitationId(id)), token).Respond(Results.NoContent));
        received.MapGet("/{id:guid}/tree", (Guid id, ClaimsPrincipal actor, ReadFamilyTree read, CancellationToken token) =>
            read.Execute(new ReadFamilyTreeQuery(actor.AccountId(), new InvitationId(id)), token).Respond(Results.Ok));
    }

    private static Task<IResult> Invite(InvitationRequest request, ClaimsPrincipal actor, InviteRelative invite, CancellationToken token) =>
        EmailAddress.Create(request.Email)
            .Bind(email => invite.Execute(new InviteRelativeCommand(actor.AccountId(), request.PersonId, email), token))
            .Respond(invitation => Results.Ok(new CreatedInvitationResponse(invitation.Id.Value)));

    private static SentInvitationResponse ToResponse(SentInvitation sent, OAuthOptions addresses) =>
        new(sent.Invitation.Id.Value, sent.Invitation.PersonId, sent.PersonName, sent.Invitation.Email.Value,
            sent.Invitation.CreatedAt, sent.Invitation.AcceptedBy is not null, addresses.InvitationPage);

    private static ReceivedInvitationResponse ToResponse(ReceivedInvitation received) =>
        new(received.Invitation.Id.Value, received.InviterName.Value, received.Invitation.PersonId, received.PersonName,
            received.Invitation.AcceptedBy is not null);
}
