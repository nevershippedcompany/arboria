using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using Genealogie.Api.Accounts;
using Genealogie.Application.Common;
using Genealogie.Application.EventSourcing;
using Genealogie.Application.Genealogy;
using Genealogie.Application.Verifications;
using Genealogie.Domain.Accounts;
using Genealogie.Domain.Genealogy;
using Genealogie.Domain.Results;
using Genealogie.Domain.Verifications;
using Genealogie.Infrastructure.EventStore;
using Genealogie.Infrastructure.PersonalData;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Genealogie.Api.Tests.Shared;

/// <summary>The API running in memory, on a throw-away event log, with codes captured instead of sent.</summary>
public sealed class ApiFactory(bool synchronizeParentageAppends = false) : WebApplicationFactory<Program>
{
    public const string PublicUrl = "https://genealogie.example.com";

    public CapturingOneTimeCodeSender Codes { get; } = new();
    public string DirectoryPath { get; } = Directory.CreateTempSubdirectory("genealogie-api-tests-").FullName;
    public string Journal => Path.Combine(DirectoryPath, "events.jsonl");
    public string DocumentDirectory => Path.Combine(DirectoryPath, "documents");

    /// <summary>The tree of a signed-in holder as a restarted API would read it.</summary>
    public async Task<Tree> Replay(HttpClient holder)
    {
        var account = (await holder.GetFromJsonAsync<AccountResponse>("/api/accounts/me"))!;
        using var store = NewStore(Services);
        return await new ReadTree(new GenealogyJournal(store)).Execute(new ReadTreeQuery(new AccountId(account.Id)), CancellationToken.None);
    }

    private static FileEventStore NewStore(IServiceProvider services) => new(
        services.GetRequiredService<IOptions<FileEventStoreOptions>>(),
        services.GetRequiredService<IPersonalDataProtector>(), services.GetRequiredService<IClock>(),
        services.GetRequiredService<IIdentifierGenerator>());

    /// <summary>A client carrying the access token of a newly registered account holder.</summary>
    public async Task<HttpClient> CreateSignedInClient(string email)
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", (await Register(email)).AccessToken);
        return client;
    }

    /// <summary>Registers an account holder, which opens a session of the API for them.</summary>
    public async Task<SessionResponse> Register(string email)
    {
        using var client = CreateClient();
        var registration = await client.PostAsJsonAsync("/api/registrations", new RegistrationRequest(email, "Ada"));
        var verification = (await registration.Content.ReadFromJsonAsync<VerificationResponse>())!;
        var confirmation = await client.PostAsJsonAsync(
            $"/api/registrations/{verification.VerificationId}/confirmation",
            new CodeConfirmationRequest(Codes.LastCodeSentTo(email)));
        return (await confirmation.Content.ReadFromJsonAsync<SessionResponse>())!;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder) =>
        builder
            .UseEnvironment("Development")
            .UseSetting("EventStore:FilePath", Path.Combine(DirectoryPath, "events.jsonl"))
            .UseSetting("Sessions:FilePath", Path.Combine(DirectoryPath, "sessions.json"))
            .UseSetting("OAuth:PublicUrl", PublicUrl)
            .UseSetting("Jwt:SigningKey", Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)))
            .UseSetting("EmailFingerprint:Key", Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)))
            .UseSetting("PersonalData:Encryption:MasterKey", Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)))
            .UseSetting("PersonalData:Encryption:KeyDirectory", Path.Combine(DirectoryPath, "keys"))
            .UseSetting("Documents:Directory", Path.Combine(DirectoryPath, "documents"))
            .ConfigureServices(services =>
            {
                services.AddSingleton<IOneTimeCodeSender>(Codes);
                services.AddSingleton<ICommuneDirectory, FictiveCommuneDirectory>();
                if (synchronizeParentageAppends)
                {
                    services.AddSingleton<IEventStore>(provider => new SimultaneousParentageStore(NewStore(provider)));
                }
            });

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);

        // The factory can be disposed more than once.
        if (Directory.Exists(DirectoryPath))
        {
            Directory.Delete(DirectoryPath, recursive: true);
        }
    }
}

/// <summary>Stands for the public directory, so that no test reaches the network.</summary>
public sealed class FictiveCommuneDirectory : ICommuneDirectory
{
    public static readonly Commune Ville = new("Ville-Fictive", "Orne, France", "61999", ["61990"], 48.7, -0.5);

    public Task<IReadOnlyList<Commune>> Search(string nameOrPostalCode, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<Commune>>(nameOrPostalCode == "61990" ? [Ville] : []);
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

public sealed class SimultaneousParentageStore(FileEventStore inner) : IEventStore, IDisposable
{
    private readonly TaskCompletionSource release = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private int graphAppends;

    public Task<EventHistory> Read(EventQuery query, CancellationToken cancellationToken) => inner.Read(query, cancellationToken);

    public async Task<Result> Append(IReadOnlyCollection<TaggedEvent> events, AppendCondition condition, CancellationToken cancellationToken)
    {
        if (events.Any(item => item.Event is ParentageRecorded))
        {
            // Both decisions must have read the same committed graph before either can append.
            if (Interlocked.Increment(ref graphAppends) == 2)
            {
                release.SetResult();
            }
            await release.Task.WaitAsync(cancellationToken);
        }
        return await inner.Append(events, condition, cancellationToken);
    }

    public void Dispose() => inner.Dispose();
}
