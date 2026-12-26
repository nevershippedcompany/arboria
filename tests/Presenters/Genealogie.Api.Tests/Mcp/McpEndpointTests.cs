using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using FluentAssertions;
using Genealogie.Api.Identification;
using Genealogie.Api.Mcp;
using Genealogie.Api.Tests.Shared;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

namespace Genealogie.Api.Tests.Mcp;

public sealed class McpEndpointTests : IAsyncDisposable
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly ApiFactory factory = new();
    private readonly List<IAsyncDisposable> clients = [];

    public async ValueTask DisposeAsync()
    {
        foreach (var client in clients)
        {
            await client.DisposeAsync();
        }

        await factory.DisposeAsync();
    }

    [Fact]
    public async Task Without_a_token_the_server_tells_where_to_get_one()
    {
        using var client = factory.CreateClient();

        var response = await client.PostAsync("/mcp", new StringContent("{}", Encoding.UTF8, "application/json"));

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        response.Headers.WwwAuthenticate.ToString()
            .Should().Contain($"resource_metadata=\"{ApiFactory.PublicUrl}/.well-known/oauth-protected-resource/mcp\"");
    }

    [Fact]
    public async Task The_resource_metadata_names_the_server_and_its_authorization_server()
    {
        using var client = factory.CreateClient();

        var metadata = await client.GetFromJsonAsync<JsonElement>("/.well-known/oauth-protected-resource/mcp");

        metadata.GetProperty("resource").GetString().Should().Be($"{ApiFactory.PublicUrl}/mcp");
        metadata.GetProperty("authorization_servers").EnumerateArray().Select(server => server.GetString())
            .Should().Equal(ApiFactory.PublicUrl);
    }

    [Fact]
    public async Task Claude_is_offered_the_tools_of_the_application()
    {
        var mcp = await Connect("ada@example.com");

        var tools = await mcp.ListToolsAsync();

        tools.Select(tool => tool.Name).Should().Contain(["whoami", "search_genealogy", "start_document_upload", "record_life_event"]);
    }

    [Fact]
    public async Task Claude_reads_the_account_of_the_person_who_authorized_it()
    {
        var mcp = await Connect("ada@example.com");

        var account = await Call<McpAccount>(mcp, "whoami");

        account.Email.Should().Be("ada@example.com");
        account.Person.Should().BeNull();
    }

    [Fact]
    public async Task Claude_learns_which_person_of_the_tree_the_holder_says_they_are()
    {
        using var holder = await factory.CreateSignedInClient("ada@example.com");
        var mcp = await Connect(holder);
        var created = await Call<JsonElement>(mcp, "create_person", new()
        {
            ["name"] = "Personne Fictive",
            ["recordKind"] = "person",
            ["privacy"] = "private_only",
        });
        var person = created.GetProperty("id").GetGuid();
        (await holder.PutAsJsonAsync("/api/accounts/me/person", new IdentificationRequest(person))).EnsureSuccessStatusCode();

        (await Call<McpAccount>(mcp, "whoami")).Person.Should().Be(new McpPerson(person, "Personne Fictive"));
    }

    // Claude acts with the tokens it got through OAuth, not with the session of the holder in the web client.
    private async Task<McpClient> Connect(string email) => await Connect(await factory.CreateSignedInClient(email));

    private async Task<McpClient> Connect(HttpClient holder)
    {
        var tokens = await new OAuthClient().Tokens(holder);
        var http = factory.CreateClient();
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokens.AccessToken);
        var transport = new HttpClientTransport(
            new HttpClientTransportOptions { Endpoint = new Uri(http.BaseAddress!, "/mcp"), TransportMode = HttpTransportMode.StreamableHttp },
            http);
        var mcp = await McpClient.CreateAsync(transport);
        clients.Add(mcp);
        return mcp;
    }

    private static async Task<T> Call<T>(McpClient mcp, string tool, Dictionary<string, object?>? arguments = null)
    {
        var result = await mcp.CallToolAsync(tool, arguments ?? []);
        var text = result.Content.OfType<TextContentBlock>().Single().Text;
        result.IsError.Should().NotBe(true, text);
        return JsonSerializer.Deserialize<T>(text, Json)!;
    }
}
