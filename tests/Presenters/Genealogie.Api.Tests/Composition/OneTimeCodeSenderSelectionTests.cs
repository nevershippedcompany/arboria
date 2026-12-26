using System.Security.Cryptography;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Genealogie.Api.Tests.Composition;

public sealed class OneTimeCodeSenderSelectionTests
{
    [Fact]
    public void Outside_development_the_api_refuses_to_start_with_codes_written_to_the_logs()
    {
        using var factory = new ConfiguredApi("Production", sender: "Log");

        var startup = Assert.Throws<InvalidOperationException>(factory.CreateClient);

        Assert.Contains("development-only", startup.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Outside_development_the_api_refuses_to_start_without_a_chosen_sender()
    {
        using var factory = new ConfiguredApi("Production", sender: null);

        Assert.Throws<InvalidOperationException>(factory.CreateClient);
    }

    [Fact]
    public void Outside_development_the_api_starts_with_codes_left_in_the_private_file()
    {
        using var factory = new ConfiguredApi("Production", sender: "File");

        using var client = factory.CreateClient();
    }

    private sealed class ConfiguredApi(string environment, string? sender) : WebApplicationFactory<Program>
    {
        private readonly string directory = Directory.CreateTempSubdirectory("genealogie-composition-").FullName;

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder
                .UseEnvironment(environment)
                .UseSetting("EventStore:FilePath", Path.Combine(directory, "events.jsonl"))
                .UseSetting("Sessions:FilePath", Path.Combine(directory, "sessions.json"))
                .UseSetting("OAuth:PublicUrl", "https://genealogie.example.com")
                .UseSetting("Jwt:SigningKey", NewKey())
                .UseSetting("EmailFingerprint:Key", NewKey())
                .UseSetting("PersonalData:Encryption:MasterKey", NewKey())
                .UseSetting("PersonalData:Encryption:KeyDirectory", Path.Combine(directory, "keys"))
                .UseSetting("Documents:Directory", Path.Combine(directory, "documents"))
                .UseSetting("Access:Operators", "ada@example.com");
            if (sender is not null)
            {
                builder.UseSetting("OneTimeCodes:Sender", sender);
            }
        }

        private static string NewKey() => Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, recursive: true);
            }
        }
    }
}
