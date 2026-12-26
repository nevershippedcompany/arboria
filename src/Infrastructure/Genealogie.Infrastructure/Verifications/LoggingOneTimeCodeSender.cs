using Genealogie.Application.Verifications;
using Genealogie.Domain.Accounts;
using Genealogie.Domain.Verifications;
using Microsoft.Extensions.Logging;

namespace Genealogie.Infrastructure.Verifications;

/// <summary>Writes the code to the logs instead of emailing it: whoever reads the logs can log in as anyone.</summary>
public sealed partial class LoggingOneTimeCodeSender(ILogger<LoggingOneTimeCodeSender> logger) : IOneTimeCodeSender
{
    public Task Send(EmailAddress recipient, VerificationId verificationId, OneTimeCode code, CancellationToken cancellationToken)
    {
        LogCodeSent(code.Value);
        return Task.CompletedTask;
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "One-time code for [masked address]: {Code}")]
    private partial void LogCodeSent(string code);
}
