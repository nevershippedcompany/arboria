using Genealogie.Application.Common;
using Genealogie.Application.EventSourcing;
using Genealogie.Application.Verifications;
using Genealogie.Domain.Accounts;
using Genealogie.Domain.Results;

namespace Genealogie.Application.Accounts.CompleteRegistration;

/// <summary>A person types back the code they received and their account is opened.</summary>
public sealed class CompleteRegistration(
    OneTimeCodeVerification<PendingRegistration> verification,
    IEventStore eventStore,
    IEmailAddressFingerprinter fingerprinter,
    IIdentifierGenerator identifiers,
    IClock clock)
{
    public Task<Result<Account>> Execute(CompleteRegistrationCommand command, CancellationToken cancellationToken) =>
        verification.Complete(command.VerificationId, command.Code, cancellationToken)
            .Bind(pending => Register(pending, cancellationToken));

    private async Task<Result<Account>> Register(PendingRegistration pending, CancellationToken cancellationToken)
    {
        var emailAddress = AccountTags.EmailAddress(fingerprinter.Fingerprint(pending.Email));
        var boundary = RegistrationBoundary.Of(emailAddress);
        var registrations = await eventStore.Read(boundary, cancellationToken);

        return await AccountRegistration
            .Register(registrations.Events, new AccountId(identifiers.NewIdentifier()), pending.Email, pending.Name, clock.Now)
            .Bind(registered => eventStore
                .Append(
                    [new TaggedEvent(registered, [AccountTags.Account(registered.AccountId), emailAddress])],
                    new AppendCondition(boundary, registrations.LastPosition),
                    cancellationToken)
                .Map(() => AccountProjection.From(registered)));
    }
}
