using System.CommandLine;
using Genealogie.Cli.Api;

namespace Genealogie.Cli.Commands;

internal static class LogoutCommand
{
    public static Command Create(GenealogieApi api)
    {
        var command = new Command("logout", "End your session: the next commands need a new login.");
        command.SetCliAction(async (_, output, cancellationToken) =>
        {
            await api.Logout(cancellationToken);
            await output.WriteLineAsync($"Logged out of {api.Address}.");
        });
        return command;
    }
}
