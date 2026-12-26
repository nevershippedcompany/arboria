using FluentAssertions;
using Genealogie.Api.OAuth;

namespace Genealogie.Api.Tests.OAuth;

public sealed class RedirectUrisTests
{
    [Theory]
    [InlineData("https://claude.ai/api/mcp/auth_callback")]
    [InlineData("https://chatgpt.com/connector_platform_oauth_redirect")]
    [InlineData("http://localhost:3118/callback")]
    [InlineData("http://127.0.0.1:51004/callback")]
    public void Codes_are_sent_back_to_Claude_ChatGPT_or_the_machine_of_the_holder(string redirectUri) =>
        RedirectUris.IsAllowed(redirectUri).Should().BeTrue();

    [Theory]
    [InlineData("https://attacker.example/api/mcp/auth_callback")]
    [InlineData("https://claude.ai.attacker.example/api/mcp/auth_callback")]
    [InlineData("https://claude.ai/elsewhere")]
    [InlineData("https://chatgpt.com/connector/oauth/abc123")]
    [InlineData("http://attacker.example/callback")]
    [InlineData("https://localhost:3118/callback")]
    [InlineData("http://user@localhost:3118/callback")]
    [InlineData("not an address")]
    [InlineData(null)]
    public void Codes_are_never_sent_anywhere_else(string? redirectUri) =>
        RedirectUris.IsAllowed(redirectUri).Should().BeFalse();
}
