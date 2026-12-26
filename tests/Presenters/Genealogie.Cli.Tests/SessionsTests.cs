using FluentAssertions;
using Genealogie.Cli.Tests.Shared;

namespace Genealogie.Cli.Tests;

public sealed class SessionsTests : IDisposable
{
    private readonly CliHarness cli = new();

    public void Dispose() => cli.Dispose();

    [Fact]
    public async Task Logging_in_with_the_emailed_code_keeps_the_session_for_the_next_commands()
    {
        await cli.LogIn("ada@example.com");

        var run = await cli.Run("whoami");

        run.ExitCode.Should().Be(0);
        run.Output.Should().Contain("Ada <ada@example.com>").And.Contain("not declared yet");
    }

    [Fact]
    public async Task The_account_is_shown_with_the_person_of_the_tree_its_holder_is()
    {
        await cli.LogIn("ada@example.com");
        var person = await cli.IdentifyHolderAs("Personne Fictive");

        (await cli.Run("whoami")).Output.Should().Contain($"In your tree: Personne Fictive ({person})");
    }

    [Fact]
    public async Task A_wrong_code_is_refused()
    {
        await cli.LogIn("ada@example.com");
        await cli.Run("logout");

        var run = await cli.Run(["login", "ada@example.com"], new StringReader("000000\n"));

        run.ExitCode.Should().Be(1);
        run.Error.Should().NotBeEmpty();
    }

    [Fact]
    public async Task A_command_asks_to_log_in_first()
    {
        var run = await cli.Run("whoami");

        run.ExitCode.Should().Be(1);
        run.Error.Should().Contain("genealogie login");
    }

    [Fact]
    public async Task Logging_out_forgets_the_session()
    {
        await cli.LogIn("ada@example.com");

        await cli.Run("logout");

        (await cli.Run("whoami")).ExitCode.Should().Be(1);
    }

    [Fact]
    public async Task Logging_out_ends_the_session_on_the_api_too()
    {
        await cli.LogIn("ada@example.com");
        var loggedOut = cli.Sessions.Find(cli.Server.BaseAddress)!;
        await cli.Run("logout");
        cli.Sessions.Save(cli.Server.BaseAddress, loggedOut with { AccessToken = "expired" });

        var run = await cli.Run("whoami");

        run.ExitCode.Should().Be(1);
        run.Error.Should().Contain("genealogie login");
    }

    [Fact]
    public async Task An_expired_access_token_is_renewed_without_logging_in_again()
    {
        await cli.LogIn("ada@example.com");
        var address = cli.Server.BaseAddress;
        var session = cli.Sessions.Find(address)!;
        cli.Sessions.Save(address, session with { AccessToken = "expired" });

        var run = await cli.Run("whoami");

        run.ExitCode.Should().Be(0);
        run.Output.Should().Contain("Ada <ada@example.com>");
        cli.Sessions.Find(address)!.SessionKey.Should().NotBe(session.SessionKey);
    }

    [Fact]
    public async Task Commands_run_side_by_side_share_one_renewal_and_stay_logged_in()
    {
        await cli.LogIn("ada@example.com");
        var address = cli.Server.BaseAddress;
        cli.Sessions.Save(address, cli.Sessions.Find(address)! with { AccessToken = "expired" });

        var runs = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => cli.Run("whoami")));

        runs.Should().AllSatisfy(run => run.ExitCode.Should().Be(0, run.Error));
        cli.Sessions.Find(address).Should().NotBeNull();
    }

    [Fact]
    public async Task An_ended_session_asks_to_log_in_again()
    {
        await cli.LogIn("ada@example.com");
        var address = cli.Server.BaseAddress;
        var session = cli.Sessions.Find(address)!;
        cli.Sessions.Save(address, session with { AccessToken = "expired", SessionKey = "ended" });

        var run = await cli.Run("whoami");

        run.ExitCode.Should().Be(1);
        run.Error.Should().Contain("ended").And.Contain("genealogie login");
        cli.Sessions.Find(address).Should().BeNull();
    }
}
