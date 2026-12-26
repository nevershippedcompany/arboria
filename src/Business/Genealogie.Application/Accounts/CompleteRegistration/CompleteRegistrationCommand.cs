using Genealogie.Domain.Verifications;

namespace Genealogie.Application.Accounts.CompleteRegistration;

public sealed record CompleteRegistrationCommand(VerificationId VerificationId, OneTimeCode Code);
