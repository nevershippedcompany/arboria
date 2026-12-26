using Genealogie.Domain.Results;

namespace Genealogie.Domain.Invitations;

public static class InvitationErrors
{
    /// <remarks>Also answers for the invitation of someone else, so that a guessed identifier learns nothing.</remarks>
    public static readonly Error NotFound =
        new("invitation.not_found", "This invitation does not exist or was withdrawn.");

    public static readonly Error PersonNotFound =
        new("invitation.person_not_found", "This person does not exist in your tree.");

    public static readonly Error NotALivingPerson =
        new("invitation.not_a_living_person", "Only an identified person who is not recorded as dead can be invited.");

    public static readonly Error OwnAddress =
        new("invitation.own_address", "This is the email address of your own account.");

    public static readonly Error PersonAlreadyInvited =
        new("invitation.person_already_invited", "This person is already invited. Withdraw their invitation first.");

    public static readonly Error AddressAlreadyInvited =
        new("invitation.address_already_invited", "This email address is already invited as another person of your tree.");

    public static readonly Error AlreadyAccepted =
        new("invitation.already_accepted", "This invitation is already accepted.");

    public static readonly Error EmailUnavailable =
        new("invitation.email_unavailable", "Invitations cannot be emailed here. Write to your relative yourself.");

    public static readonly Error TooManyEmails =
        new("invitation.too_many_emails", "Too many invitations were emailed in the last 24 hours. Try again later.");
}
