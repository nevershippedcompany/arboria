using Genealogie.Domain.Results;

namespace Genealogie.Domain.Accounts;

public static class AccountErrors
{
    public static readonly Error InvalidEmailAddress =
        new("account.invalid_email_address", "The email address is not valid.");

    public static readonly Error InvalidName =
        new("account.invalid_name", "The name is required and must not exceed 100 characters.");

    public static readonly Error EmailAlreadyRegistered =
        new("account.email_already_registered", "An account already exists for this email address.");

    public static readonly Error NotFound =
        new("account.not_found", "No account was found.");
}
