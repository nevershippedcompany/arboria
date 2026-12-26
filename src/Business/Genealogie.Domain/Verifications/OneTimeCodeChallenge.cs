using Genealogie.Domain.Results;

namespace Genealogie.Domain.Verifications;

/// <summary>
/// A one-time code waiting to be typed back. It is short-lived and allows only a few attempts, which keeps
/// guessing a six-digit code out of reach.
/// </summary>
public sealed class OneTimeCodeChallenge
{
    public const int MaximumAttempts = 5;

    private readonly Lock gate = new();

    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(10);

    private OneTimeCodeChallenge(OneTimeCode code, DateTimeOffset expiresAt)
    {
        Code = code;
        ExpiresAt = expiresAt;
        RemainingAttempts = MaximumAttempts;
    }

    public OneTimeCode Code { get; }

    public DateTimeOffset ExpiresAt { get; }

    public int RemainingAttempts { get; private set; }

    public static OneTimeCodeChallenge Issue(OneTimeCode code, DateTimeOffset issuedAt) =>
        new(code, issuedAt + Lifetime);

    /// <summary>Consumes one attempt and checks the submitted code against the expected one.</summary>
    public Result Attempt(OneTimeCode submitted, DateTimeOffset attemptedAt)
    {
        lock (gate)
        {
            if (attemptedAt >= ExpiresAt)
            {
                return VerificationErrors.Expired;
            }

            if (RemainingAttempts == 0)
            {
                return VerificationErrors.TooManyAttempts;
            }

            if (Code.Matches(submitted))
            {
                RemainingAttempts = 0;
                return Result.Ok();
            }

            RemainingAttempts--;
            return VerificationErrors.WrongCode;
        }
    }

    /// <summary>Whether the challenge can no longer succeed, whatever code is submitted.</summary>
    public bool IsSpent(DateTimeOffset at) => at >= ExpiresAt || RemainingAttempts == 0;
}
