using Genealogie.Application.EventSourcing;
using Genealogie.Application.Verifications;
using Genealogie.Domain.Accounts;
using Genealogie.Domain.Results;
using Genealogie.Domain.Verifications;

namespace Genealogie.Application.Accounts.RequestRegistration;

/// <summary>A person asks to open an account: a code is sent to their email address to prove they own it.</summary>
public sealed class RequestRegistration(
    IEventStore eventStore,
    IEmailAddressFingerprinter fingerprinter,
    OneTimeCodeVerification<PendingRegistration> verification)
{
    public async Task<Result<VerificationId>> Execute(RequestRegistrationCommand command, CancellationToken cancellationToken)
    {
        var emailAddress = AccountTags.EmailAddress(fingerprinter.Fingerprint(command.Email));
        var registrations = await eventStore.Read(RegistrationBoundary.Of(emailAddress), cancellationToken);

        return await AccountRegistration.EnsureEmailIsAvailable(registrations.Events)
            .Map(() => verification.Start(
                command.Email,
                (id, challenge) => new PendingRegistration(id, command.Email, command.Name, challenge),
                cancellationToken));
    }
}
