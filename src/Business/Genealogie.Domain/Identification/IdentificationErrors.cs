using Genealogie.Domain.Results;

namespace Genealogie.Domain.Identification;

public static class IdentificationErrors
{
    /// <remarks>Also answers for a person of another tree, so that a guessed identifier learns nothing.</remarks>
    public static readonly Error PersonNotFound =
        new("identification.person_not_found", "This person does not exist in your tree.");

    public static readonly Error NotALivingPerson =
        new("identification.not_a_living_person", "Only an identified person who is not recorded as dead can be the account holder.");

    public static readonly Error TreeAlreadyStarted =
        new("identification.tree_already_started", "This tree already has people: say which one is the account holder instead.");

    public static readonly Error InvalidBirthDate =
        new("identification.invalid_birth_date", "The birth date of a living person is neither in the future nor more than 130 years ago.");
}
