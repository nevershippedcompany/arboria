using FluentAssertions;
using Genealogie.Cli.Tests.Shared;

namespace Genealogie.Cli.Tests;

public sealed class HelpTests : IDisposable
{
    private readonly CliHarness cli = new();

    public void Dispose() => cli.Dispose();

    [Fact]
    public async Task The_help_keeps_the_choice_of_the_environment_to_the_developers()
    {
        var run = await cli.Run("--help");

        run.Output.Should().NotContain(ApiAddress.Variable).And.NotContain("environment");
    }

}
