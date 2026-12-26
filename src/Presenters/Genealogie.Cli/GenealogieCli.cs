using System.CommandLine;
using Genealogie.Cli.Api;
using Genealogie.Cli.Commands;
using Genealogie.Cli.Sessions;

namespace Genealogie.Cli;

public static class GenealogieCli
{
    /// <param name="http">A client whose base address is the API to call.</param>
    /// <param name="sessions">Where the session of each environment is kept.</param>
    /// <param name="input">Where the login code is read from.</param>
    public static RootCommand Create(HttpClient http, SessionStore sessions, TextReader input)
    {
        var api = new GenealogieApi(http, sessions);

        // One line per paragraph: the help wraps them to the width of the terminal.
        var root = new RootCommand("""
            Arboria from the command line.

            Every command acts on the Arboria account you log in to with `genealogie login <email>`. Run `genealogie <command> --help` for the details of a command. The commands of the application go next to these three, in Commands/, each with its own file.
            """)
        {
            LoginCommand.Create(api, input),
            LogoutCommand.Create(api),
            WhoAmICommand.Create(api),
            DocumentCommand.Create(api),
            McpCommand.Create(api.Address),
        };
        GuidedCommand.EnableGuides(root);
        return root;
    }
}
