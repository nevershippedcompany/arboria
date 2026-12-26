using System.CommandLine;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using Genealogie.Api.Accounts;
using Genealogie.Api.Identification;
using Genealogie.Application.Genealogy;
using Genealogie.Application.Verifications;
using Genealogie.Cli.Sessions;
using Genealogie.Domain.Accounts;
using Genealogie.Domain.Genealogy;
using Genealogie.Domain.Verifications;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Genealogie.Cli.Tests.Shared;

/// <summary>What a run of the CLI wrote, and how it ended.</summary>
public sealed record CliRun(int ExitCode, string Output, string Error);

/// <summary>The CLI calling the API running in memory, with codes captured instead of emailed and sessions kept apart.</summary>
public sealed class CliHarness : WebApplicationFactory<global::Program>
{
    public CapturingOneTimeCodeSender Codes { get; } = new();

    public string WorkingDirectory { get; } = Directory.CreateTempSubdirectory("genealogie-cli-tests-").FullName;

    public SessionStore Sessions => new(Path.Combine(WorkingDirectory, "sessions.json"));

    /// <summary>Runs the CLI; <paramref name="typed"/> is what the person types when asked, such as the login code.</summary>
    public async Task<CliRun> Run(string[] args, TextReader? typed = null)
    {
        using var http = CreateClient();
        var output = new StringWriter();
        var error = new StringWriter();
        var exitCode = await GenealogieCli.Create(http, Sessions, typed ?? TextReader.Null)
            .Parse(args)
            .InvokeAsync(new InvocationConfiguration { Output = output, Error = error });
        return new CliRun(exitCode, output.ToString(), error.ToString());
    }

    public Task<CliRun> Run(params string[] args) => Run(args, typed: null);

    /// <summary>Registers an account holder through the API, then logs them in with the CLI.</summary>
    public async Task LogIn(string email)
    {
        using var http = CreateClient();
        var registration = await http.PostAsJsonAsync("/api/registrations", new RegistrationRequest(email, "Ada"));
        var verification = (await registration.Content.ReadFromJsonAsync<VerificationResponse>())!;
        await http.PostAsJsonAsync(
            $"/api/registrations/{verification.VerificationId}/confirmation",
            new CodeConfirmationRequest(Codes.LastCodeSentTo(email)));

        await Run(["login", email], new CodeReader(() => Codes.LastCodeSentTo(email)));
    }

    /// <summary>Records a person in the tree of the account logged in, whose holder then says they are that person.</summary>
    public async Task<Guid> IdentifyHolderAs(string name)
    {
        using var http = CreateClient();
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", Sessions.Find(http.BaseAddress!)!.AccessToken);
        var account = (await http.GetFromJsonAsync<AccountResponse>("/api/accounts/me"))!;
        using var scope = Services.CreateScope();
        var recorded = await scope.ServiceProvider.GetRequiredService<RecordPerson>().Execute(
            new RecordPersonCommand(new AccountId(account.Id), new Person(Guid.Empty, name, "person", "private_only"), IsCorrection: false),
            CancellationToken.None);
        var person = recorded.Match(id => id, error => throw new InvalidOperationException(error.Message));
        (await http.PutAsJsonAsync("/api/accounts/me/person", new IdentificationRequest(person))).EnsureSuccessStatusCode();
        return person;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder) =>
        builder
            .UseEnvironment("Development")
            .UseSetting("Access:Operators", "ada@example.com, grace@example.com")
            .UseSetting("Jwt:SigningKey", Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)))
            .UseSetting("EmailFingerprint:Key", Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)))
            .UseSetting("PersonalData:Encryption:MasterKey", Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)))
            .UseSetting("PersonalData:Encryption:KeyDirectory", Path.Combine(WorkingDirectory, "keys"))
            .UseSetting("Documents:Directory", Path.Combine(WorkingDirectory, "documents"))
            .UseSetting("EventStore:FilePath", Path.Combine(WorkingDirectory, "events.jsonl"))
            .UseSetting("Sessions:FilePath", Path.Combine(WorkingDirectory, "api-sessions.json"))
            .ConfigureServices(services => services.AddSingleton<IOneTimeCodeSender>(Codes));

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);

        // The factory can be disposed more than once.
        if (Directory.Exists(WorkingDirectory))
        {
            Directory.Delete(WorkingDirectory, recursive: true);
        }
    }
}

/// <summary>Types the code once it has been sent, as the person reads it from their email.</summary>
public sealed class CodeReader(Func<string> code) : TextReader
{
    public override string? ReadLine() => code();

    public override ValueTask<string?> ReadLineAsync(CancellationToken cancellationToken) => ValueTask.FromResult<string?>(code());
}

public sealed class CapturingOneTimeCodeSender : IOneTimeCodeSender
{
    private readonly Dictionary<string, string> lastCodes = [];

    public string LastCodeSentTo(string email) => lastCodes[email];

    public Task Send(EmailAddress recipient, VerificationId verificationId, OneTimeCode code, CancellationToken cancellationToken)
    {
        lastCodes[recipient.Value] = code.Value;
        return Task.CompletedTask;
    }
}
