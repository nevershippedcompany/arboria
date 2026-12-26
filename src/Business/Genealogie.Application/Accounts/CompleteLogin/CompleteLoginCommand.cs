using Genealogie.Domain.Verifications;

namespace Genealogie.Application.Accounts.CompleteLogin;

public sealed record CompleteLoginCommand(VerificationId VerificationId, OneTimeCode Code);
