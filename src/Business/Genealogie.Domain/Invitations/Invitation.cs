using Genealogie.Domain.Accounts;
using Genealogie.Domain.Results;

namespace Genealogie.Domain.Invitations;

/// <summary>An invitation in use, waiting for the owner of the address until <paramref name="AcceptedBy"/> is known.</summary>
public sealed record Invitation(
    InvitationId Id, AccountId Inviter, Guid PersonId, EmailAddress Email, DateTimeOffset CreatedAt, AccountId? AcceptedBy)
{
    /// <summary>In a tree, a person has one address and an address is one person.</summary>
    public static Result EnsureIsNew(IReadOnlyCollection<Invitation> sameTree, Guid personId, EmailAddress email) =>
        sameTree.Any(invitation => invitation.PersonId == personId) ? InvitationErrors.PersonAlreadyInvited
            : sameTree.Any(invitation => invitation.Email == email) ? InvitationErrors.AddressAlreadyInvited
            : Result.Ok();
}
