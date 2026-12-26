namespace Genealogie.Domain.Verifications;

/// <summary>An operation put on hold until the person types back the one-time code they received.</summary>
public interface IPendingVerification
{
    VerificationId Id { get; }

    OneTimeCodeChallenge Challenge { get; }
}
