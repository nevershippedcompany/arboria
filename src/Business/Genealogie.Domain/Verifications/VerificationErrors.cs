using Genealogie.Domain.Results;

namespace Genealogie.Domain.Verifications;

public static class VerificationErrors
{
    public static readonly Error InvalidCodeFormat =
        new("verification.invalid_code_format", $"The code must be made of {OneTimeCode.Length} digits.");

    public static readonly Error NotFound =
        new("verification.not_found", "This verification does not exist or is over. Ask for a new code.");

    public static readonly Error Expired =
        new("verification.expired", "The code has expired. Ask for a new code.");

    public static readonly Error TooManyAttempts =
        new("verification.too_many_attempts", "Too many wrong codes were submitted. Ask for a new code.");

    public static readonly Error WrongCode =
        new("verification.wrong_code", "The code is not correct.");
}
