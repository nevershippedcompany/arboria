using Genealogie.Application.Verifications;
using Genealogie.Domain.Accounts;
using Genealogie.Domain.Verifications;
using Genealogie.Infrastructure.Loops;
using Microsoft.Extensions.Options;

namespace Genealogie.Infrastructure.Verifications;

/// <summary>Emails the code with a Loops transactional email.</summary>
public sealed class LoopsOneTimeCodeSender(HttpClient http, IOptions<LoopsOptions> options) : IOneTimeCodeSender
{
    public Task Send(EmailAddress recipient, VerificationId verificationId, OneTimeCode code, CancellationToken cancellationToken) =>
        http.SendLoopsEmail(options.Value.ApiKey, options.Value.OneTimeCodeTransactionalId, recipient,
            new { code = code.Value }, cancellationToken);
}
