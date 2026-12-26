using Genealogie.Domain.Verifications;

namespace Genealogie.Domain.Accounts;

/// <summary>A login waiting for the account holder to prove they own the account's email address.</summary>
public sealed record PendingLogin(
    VerificationId Id,
    AccountId AccountId,
    OneTimeCodeChallenge Challenge) : IPendingVerification;
