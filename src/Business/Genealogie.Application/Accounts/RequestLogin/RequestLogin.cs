using Genealogie.Application.EventSourcing;
using Genealogie.Application.Verifications;
using Genealogie.Domain.Accounts;
using Genealogie.Domain.Results;
using Genealogie.Domain.Verifications;

namespace Genealogie.Application.Accounts.RequestLogin;

/// <summary>An account holder asks to log in: a code is sent to the account's email address.</summary>
public sealed class RequestLogin(
    IEventStore eventStore,
    IEmailAddressFingerprinter fingerprinter,
    OneTimeCodeVerification<PendingLogin> verification)
{
    public async Task<Result<VerificationId>> Execute(RequestLoginCommand command, CancellationToken cancellationToken)
    {
        var emailAddress = AccountTags.EmailAddress(fingerprinter.Fingerprint(command.Email));
        var registrations = await eventStore.Read(RegistrationBoundary.Of(emailAddress), cancellationToken);

        return await AccountProjection.Project(registrations.Events)
            .ToResult(AccountErrors.NotFound)
            .Map(account => verification.Start(
                account.Email,
                (id, challenge) => new PendingLogin(id, account.Id, challenge),
                cancellationToken));
    }
}
