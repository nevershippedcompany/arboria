using System.CommandLine;
using Genealogie.Cli.Api;

namespace Genealogie.Cli.Commands;

internal static class WhoAmICommand
{
    public static Command Create(GenealogieApi api)
    {
        var command = new Command("whoami", "Show the account you are logged in to, and which person of your tree you are.");
        command.SetCliAction(async (_, output, cancellationToken) =>
        {
            var account = await api.CurrentAccount(cancellationToken);
            await output.WriteLineAsync($"{account.Name} <{account.Email}> on {api.Address}");
            var identification = await api.CurrentPerson(cancellationToken);
            await output.WriteLineAsync(identification.PersonId is { } personId
                ? $"In your tree: {identification.Name} ({personId})"
                : "In your tree: not declared yet, open your record in the web application to say it is yours.");
        });
        return command;
    }
}
