using Genealogie.Application.EventSourcing;
using Genealogie.Application.Verifications;
using Genealogie.Domain.Accounts;
using Genealogie.Domain.Results;

namespace Genealogie.Application.Accounts.CompleteLogin;

/// <summary>An account holder types back the code they received and is logged in.</summary>
public sealed class CompleteLogin(OneTimeCodeVerification<PendingLogin> verification, IEventStore eventStore)
{
    public Task<Result<Account>> Execute(CompleteLoginCommand command, CancellationToken cancellationToken) =>
        verification.Complete(command.VerificationId, command.Code, cancellationToken)
            .Bind(pending => eventStore.FindAccount(pending.AccountId, cancellationToken));
}
