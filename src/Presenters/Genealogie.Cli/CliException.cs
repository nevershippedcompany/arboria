namespace Genealogie.Cli;

/// <summary>
/// A command that cannot be carried out for a reason the person can act on (not logged in, rejected input, …). It is
/// written to the error output instead of a stack trace.
/// </summary>
public sealed class CliException : Exception
{
    public CliException()
    {
    }

    public CliException(string message)
        : base(message)
    {
    }

    public CliException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
