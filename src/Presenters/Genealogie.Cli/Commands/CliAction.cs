using System.CommandLine;

namespace Genealogie.Cli.Commands;

internal static class CliAction
{
    /// <summary>Runs the action, writing a <see cref="CliException"/> to the error output with the exit code 1.</summary>
    public static void SetCliAction(this Command command, Func<ParseResult, TextWriter, CancellationToken, Task> action) =>
        command.SetAction(async (parseResult, cancellationToken) =>
        {
            try
            {
                await action(parseResult, parseResult.InvocationConfiguration.Output, cancellationToken);
                return 0;
            }
            catch (CliException exception)
            {
                await parseResult.InvocationConfiguration.Error.WriteLineAsync(exception.Message);
                return 1;
            }
        });
}
