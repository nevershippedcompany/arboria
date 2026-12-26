using Genealogie.Application.Common;
using Genealogie.Domain.Accounts;
using Genealogie.Domain.Results;
using Genealogie.Domain.Verifications;

namespace Genealogie.Application.Verifications;

/// <summary>Puts an operation on hold behind a one-time code sent by email, and releases it once the code is typed back.</summary>
public sealed class OneTimeCodeVerification<TPending>(
    IPendingVerificationStore<TPending> store,
    IOneTimeCodeGenerator codes,
    IOneTimeCodeSender sender,
    IIdentifierGenerator identifiers,
    IClock clock) where TPending : IPendingVerification
{
    public async Task<VerificationId> Start(
        EmailAddress recipient,
        Func<VerificationId, OneTimeCodeChallenge, TPending> holdOperation,
        CancellationToken cancellationToken)
    {
        var challenge = OneTimeCodeChallenge.Issue(codes.Generate(), clock.Now);
        var pending = holdOperation(new VerificationId(identifiers.NewIdentifier()), challenge);

        await store.Save(pending, cancellationToken);
        await sender.Send(recipient, pending.Id, challenge.Code, cancellationToken);
        return pending.Id;
    }

    public Task<Result<TPending>> Complete(VerificationId id, OneTimeCode code, CancellationToken cancellationToken) =>
        store.Find(id, cancellationToken)
            .ToResult(VerificationErrors.NotFound)
            .Bind(pending => Attempt(pending, code, cancellationToken));

    private async Task<Result<TPending>> Attempt(TPending pending, OneTimeCode code, CancellationToken cancellationToken)
    {
        var now = clock.Now;
        var outcome = pending.Challenge.Attempt(code, now);

        // A code is single-use, and a challenge that can no longer succeed is not worth keeping.
        if (outcome.IsSuccess || pending.Challenge.IsSpent(now))
        {
            await store.Remove(pending.Id, cancellationToken);
        }
        else
        {
            await store.Save(pending, cancellationToken);
        }

        return outcome.Map(() => pending);
    }
}
