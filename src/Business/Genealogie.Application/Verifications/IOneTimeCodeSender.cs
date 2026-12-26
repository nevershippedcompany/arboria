using Genealogie.Domain.Accounts;
using Genealogie.Domain.Verifications;

namespace Genealogie.Application.Verifications;

public interface IOneTimeCodeSender
{
    Task Send(EmailAddress recipient, VerificationId verificationId, OneTimeCode code, CancellationToken cancellationToken);
}
