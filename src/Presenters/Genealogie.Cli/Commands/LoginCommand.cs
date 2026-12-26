using System.CommandLine;
using Genealogie.Cli.Api;

namespace Genealogie.Cli.Commands;

internal static class LoginCommand
{
    public static Command Create(GenealogieApi api, TextReader input)
    {
        var email = new Argument<string>("email") { Description = "The email address of your Arboria account." };
        var command = new GuidedCommand("login", "Log in to your Arboria account with a one-time code.", """
            Type the one-time code back when asked. The session is kept for the next
            commands and renewed as they run; it ends after 30 days without any
            command, or on `genealogie logout`: log in again then.
            """)
        {
            email,
        };

        command.SetCliAction(async (parseResult, output, cancellationToken) =>
        {
            var verificationId = await api.RequestLogin(parseResult.GetRequiredValue(email), cancellationToken);
            await output.WriteAsync($"Request reference: {verificationId}. Code: ");
            var code = (await input.ReadLineAsync(cancellationToken))?.Trim();
            if (string.IsNullOrEmpty(code))
            {
                throw new CliException("No code was typed: the login is cancelled.");
            }

            var session = await api.CompleteLogin(verificationId, code, cancellationToken);
            await output.WriteLineAsync($"Logged in to {api.Address} as {session.Email}.");
        });
        return command;
    }
}
