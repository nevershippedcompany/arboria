using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using FluentAssertions;
using Microsoft.AspNetCore.WebUtilities;
using Genealogie.Api.Accounts;
using Genealogie.Api.OAuth;
using Genealogie.Api.Tests.Shared;

namespace Genealogie.Api.Tests.OAuth;

public sealed class OAuthEndpointsTests : IDisposable
{
    private readonly ApiFactory factory = new();
    private readonly OAuthClient claude = new();

    public void Dispose() => factory.Dispose();

    [Fact]
    public async Task The_metadata_tells_where_to_authorize_and_get_tokens()
    {
        using var client = factory.CreateClient();

        var metadata = await client.GetFromJsonAsync<AuthorizationServerMetadata>("/.well-known/oauth-authorization-server");

        metadata.Should().BeEquivalentTo(new
        {
            Issuer = ApiFactory.PublicUrl,
            AuthorizationEndpoint = $"{ApiFactory.PublicUrl}/authorize",
            TokenEndpoint = $"{ApiFactory.PublicUrl}/api/oauth/token",
            RegistrationEndpoint = $"{ApiFactory.PublicUrl}/api/oauth/clients",
        });
        metadata!.CodeChallengeMethodsSupported.Should().Equal("S256");
        metadata.TokenEndpointAuthMethodsSupported.Should().Equal("none");
        metadata.AuthorizationResponseIssParameterSupported.Should().BeTrue();
    }

    [Theory]
    [InlineData(RedirectUris.Claude)]
    [InlineData(RedirectUris.ChatGpt)]
    public async Task An_assistant_registers_itself_as_a_public_client(string redirectUri)
    {
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/oauth/clients", new ClientRegistrationRequest([redirectUri], "Assistant"));

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var registration = (await response.Content.ReadFromJsonAsync<ClientRegistrationResponse>())!;
        registration.ClientId.Should().NotBeNullOrWhiteSpace();
        registration.Should().BeEquivalentTo(new { RedirectUris = new[] { redirectUri }, TokenEndpointAuthMethod = "none" });
    }

    [Fact]
    public async Task A_client_sending_codes_elsewhere_than_to_Claude_is_refused()
    {
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/oauth/clients", new ClientRegistrationRequest(["https://attacker.example/callback"], null));

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.Content.ReadFromJsonAsync<OAuthErrorResponse>())!.Error.Should().Be("invalid_redirect_uri");
    }

    [Fact]
    public async Task Only_a_signed_in_holder_authorizes_a_client()
    {
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/oauth/authorizations", claude.Request());

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Authorizing_sends_the_holder_back_to_Claude_with_a_code_the_state_and_the_issuer()
    {
        using var holder = await factory.CreateSignedInClient("ada@example.com");

        var response = await holder.PostAsJsonAsync("/api/oauth/authorizations", claude.Request());

        var redirect = new Uri((await response.Content.ReadFromJsonAsync<AuthorizationResponse>())!.RedirectUrl);
        redirect.GetLeftPart(UriPartial.Path).Should().Be(RedirectUris.Claude);
        var query = QueryHelpers.ParseQuery(redirect.Query);
        query["code"].ToString().Should().NotBeNullOrWhiteSpace();
        query["state"].ToString().Should().Be("state-1");
        query["iss"].ToString().Should().Be(ApiFactory.PublicUrl);
    }

    [Fact]
    public async Task A_code_is_never_sent_elsewhere_than_to_Claude()
    {
        using var holder = await factory.CreateSignedInClient("ada@example.com");

        var response = await holder.PostAsJsonAsync("/api/oauth/authorizations", claude.Request("https://attacker.example/callback"));

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await ProblemCode(response)).Should().Be("oauth.invalid_redirect_uri");
    }

    [Fact]
    public async Task An_authorization_without_a_code_challenge_is_refused()
    {
        using var holder = await factory.CreateSignedInClient("ada@example.com");

        var response = await holder.PostAsJsonAsync("/api/oauth/authorizations", claude.Request() with { CodeChallengeMethod = "plain" });

        (await ProblemCode(response)).Should().Be("oauth.invalid_request");
    }

    [Fact]
    public async Task The_code_is_exchanged_for_tokens_acting_for_the_holder()
    {
        using var holder = await factory.CreateSignedInClient("ada@example.com");
        using var client = factory.CreateClient();

        var response = await client.PostAsync("/api/oauth/token", claude.Exchange(await claude.Authorize(holder)));

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Headers.CacheControl!.NoStore.Should().BeTrue();
        var tokens = (await response.Content.ReadFromJsonAsync<TokenResponse>())!;
        tokens.Should().BeEquivalentTo(new { TokenType = "Bearer", ExpiresIn = 15 * 60 });
        tokens.RefreshToken.Should().NotBeNullOrWhiteSpace();
        (await OpenMcpServer(tokens.AccessToken)).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task A_code_is_exchanged_only_once()
    {
        using var holder = await factory.CreateSignedInClient("ada@example.com");
        using var client = factory.CreateClient();
        var code = await claude.Authorize(holder);
        await client.PostAsync("/api/oauth/token", claude.Exchange(code));

        var response = await client.PostAsync("/api/oauth/token", claude.Exchange(code));

        await ShouldBeRefused(response, "invalid_grant");
    }

    [Fact]
    public async Task A_code_is_exchanged_only_with_the_verifier_of_its_challenge()
    {
        using var holder = await factory.CreateSignedInClient("ada@example.com");
        using var client = factory.CreateClient();

        var response = await client.PostAsync("/api/oauth/token", claude.Exchange(await claude.Authorize(holder), new OAuthClient().CodeVerifier));

        await ShouldBeRefused(response, "invalid_grant");
    }

    [Fact]
    public async Task The_refresh_token_gives_new_tokens_and_works_only_once()
    {
        using var holder = await factory.CreateSignedInClient("ada@example.com");
        using var client = factory.CreateClient();
        var tokens = await claude.Tokens(holder);

        var renewal = await client.PostAsync("/api/oauth/token", OAuthClient.Refresh(tokens.RefreshToken));
        var renewed = (await renewal.Content.ReadFromJsonAsync<TokenResponse>())!;

        renewed.RefreshToken.Should().NotBe(tokens.RefreshToken);
        (await OpenMcpServer(renewed.AccessToken)).StatusCode.Should().Be(HttpStatusCode.OK);
        await ShouldBeRefused(await client.PostAsync("/api/oauth/token", OAuthClient.Refresh(tokens.RefreshToken)), "invalid_grant");
    }

    [Fact]
    public async Task Only_codes_and_refresh_tokens_are_exchanged()
    {
        using var client = factory.CreateClient();

        var response = await client.PostAsync(
            "/api/oauth/token",
            new FormUrlEncodedContent(new Dictionary<string, string> { ["grant_type"] = "client_credentials" }));

        await ShouldBeRefused(response, "unsupported_grant_type");
    }

    [Fact]
    public async Task The_tokens_of_an_assistant_open_the_MCP_server_and_nothing_else()
    {
        using var holder = await factory.CreateSignedInClient("ada@example.com");
        var tokens = await claude.Tokens(holder);
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokens.AccessToken);

        (await client.GetAsync(new Uri("/api/accounts/me", UriKind.Relative))).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        var renewal = await client.PostAsJsonAsync("/api/sessions/renewal", new SessionKeyRequest(tokens.RefreshToken));
        renewal.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task The_session_of_the_web_client_does_not_open_the_MCP_server()
    {
        var session = await factory.Register("ada@example.com");
        using var client = factory.CreateClient();

        (await OpenMcpServer(session.AccessToken)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        await ShouldBeRefused(await client.PostAsync("/api/oauth/token", OAuthClient.Refresh(session.SessionKey)), "invalid_grant");
    }

    private async Task<HttpResponseMessage> OpenMcpServer(string accessToken)
    {
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Post, "/mcp")
        {
            Content = new StringContent(
                """{"jsonrpc":"2.0","id":1,"method":"initialize","params":{"protocolVersion":"2025-06-18","capabilities":{},"clientInfo":{"name":"test","version":"1"}}}""",
                Encoding.UTF8,
                "application/json"),
            Headers = { Authorization = new AuthenticationHeaderValue("Bearer", accessToken) },
        };
        request.Headers.Accept.ParseAdd("application/json, text/event-stream");
        return await client.SendAsync(request);
    }

    private static async Task ShouldBeRefused(HttpResponseMessage response, string error)
    {
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.Content.ReadFromJsonAsync<OAuthErrorResponse>())!.Error.Should().Be(error);
    }

    private static async Task<string?> ProblemCode(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString();
}
