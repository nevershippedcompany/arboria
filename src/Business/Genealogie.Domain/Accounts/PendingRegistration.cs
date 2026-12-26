using Genealogie.Domain.Verifications;

namespace Genealogie.Domain.Accounts;

/// <summary>A registration waiting for the person to prove they own the email address.</summary>
public sealed record PendingRegistration(
    VerificationId Id,
    EmailAddress Email,
    AccountName Name,
    OneTimeCodeChallenge Challenge) : IPendingVerification;
