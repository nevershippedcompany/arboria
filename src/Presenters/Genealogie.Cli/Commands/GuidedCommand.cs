using System.CommandLine;
using System.CommandLine.Help;
using System.CommandLine.Invocation;

namespace Genealogie.Cli.Commands;

/// <summary>
/// A command whose help ends with a guide too long for its description, which the list of commands also shows. The
/// guide is written as is: wrap it to 80 columns, the narrowest common terminal.
/// </summary>
internal sealed class GuidedCommand(string name, string description, string guide) : Command(name, description)
{
    public string Guide { get; } = guide;

    /// <summary>Makes the help option of <paramref name="root"/> write the guide of the command it is asked about.</summary>
    public static void EnableGuides(RootCommand root)
    {
        var help = root.Options.OfType<HelpOption>().Single();
        help.Action = new GuideAction((HelpAction)help.Action!);
    }

    private sealed class GuideAction(HelpAction help) : SynchronousCommandLineAction
    {
        public override int Invoke(ParseResult parseResult)
        {
            var exitCode = help.Invoke(parseResult);
            if (parseResult.CommandResult.Command is GuidedCommand command)
            {
                parseResult.InvocationConfiguration.Output.WriteLine(command.Guide);
            }

            return exitCode;
        }
    }
}
