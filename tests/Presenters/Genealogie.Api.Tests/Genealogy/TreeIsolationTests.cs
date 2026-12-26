using System.Net;
using System.Net.Http.Headers;
using System.Reflection;
using System.Text;
using System.Text.Json;
using FluentAssertions;
using Genealogie.Api.Mcp;
using Genealogie.Api.Tests.Shared;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace Genealogie.Api.Tests.Genealogy;

/// <summary>Someone who knows every identifier of the tree of another account can neither read nor change anything in it.</summary>
public sealed class TreeIsolationTests : IAsyncLifetime, IDisposable
{
    private static readonly byte[] Pdf = Encoding.ASCII.GetBytes("%PDF-1.4\nfictive\n%%EOF");

    private readonly ApiFactory factory = new();
    private HttpClient ada = null!;
    private HttpClient grace = null!;
    private McpClient adaAssistant = null!;
    private McpClient graceAssistant = null!;
    private Guid parent, child, birth, ruledOut, participant, place, source, document, ticket;

    public async Task InitializeAsync()
    {
        ada = await factory.CreateSignedInClient("ada@example.com");
        grace = await factory.CreateSignedInClient("grace@example.com");
        adaAssistant = await Connect(ada);
        graceAssistant = await Connect(grace);

        // Both know the same certainty level, so that a refusal below never comes from its absence.
        foreach (var assistant in new[] { adaAssistant, graceAssistant })
        {
            await Succeed(assistant, "record_certainty", new() { ["code"] = "HYPOTHESE", ["label"] = "Hypothèse", ["definition"] = "Fictive.", ["order"] = 1 });
        }
        parent = await Create("create_person", Person("Parent Secret"));
        child = await Create("create_person", Person("Enfant Secret"));
        place = await Create("record_place", new() { ["place"] = Place });
        source = await Create("create_source", new() { ["source"] = new { title = "Source Secret", kind = "civil_record", accessLevel = "public" } });
        birth = await Create("record_life_event", new() { ["lifeEvent"] = Birth(child) });
        ruledOut = await Create("record_life_event", new() { ["lifeEvent"] = Birth(child) });
        await Succeed(adaAssistant, "rule_out_life_event", new() { ["id"] = ruledOut, ["reason"] = "Homonyme." });
        participant = await Create("record_participant", new() { ["participant"] = Witness(birth) });
        await Succeed(adaAssistant, "attach_evidence", new() { ["evidence"] = Evidence(birth, source) });
        document = await StartUpload();
        (await ada.PutAsync($"/api/genealogy/documents/{document}/upload", new ByteArrayContent(Pdf))).EnsureSuccessStatusCode();
        ticket = await StartUpload();
    }

    public async Task DisposeAsync()
    {
        await adaAssistant.DisposeAsync();
        await graceAssistant.DisposeAsync();
    }

    public void Dispose()
    {
        ada.Dispose();
        grace.Dispose();
        factory.Dispose();
    }

    [Fact]
    public async Task Nothing_of_another_tree_is_ever_read()
    {
        (await grace.GetStringAsync("/api/genealogy/tree")).Should().NotContain("Secret");
        (await Call(graceAssistant, "search_genealogy", new() { ["query"] = "Secret" })).Text.Should().NotContain("Secret");
        (await Call(graceAssistant, "read_person", new() { ["personId"] = child })).IsError.Should().BeTrue();
        (await grace.GetAsync($"/api/genealogy/documents/{document}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await grace.GetAsync($"/api/genealogy/documents/{ticket}/upload")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await ada.GetStringAsync("/api/genealogy/tree")).Should().Contain("Secret");
    }

    [Fact]
    public async Task No_tool_changes_another_tree_nor_refers_to_it()
    {
        var grandson = JsonDocument.Parse(await Succeed(graceAssistant, "create_person", Person("Personne de Grace"))).RootElement.GetProperty("id").GetGuid();
        var before = await ada.GetStringAsync("/api/genealogy/tree");
        const string reason = "Tentative.";
        (string Tool, Dictionary<string, object?> Arguments)[] attempts =
        [
            ("correct_person", new(Person("Usurpation")) { ["id"] = child }),
            ("withdraw_person", new() { ["id"] = child, ["reason"] = reason }),
            ("merge_people", new() { ["keptId"] = grandson, ["absorbedId"] = child, ["reason"] = reason, ["dryRun"] = false }),
            ("merge_people", new() { ["keptId"] = child, ["absorbedId"] = grandson, ["reason"] = reason, ["dryRun"] = false }),
            ("record_life_event", new() { ["lifeEvent"] = Birth(child) }),
            ("record_life_event", new() { ["lifeEvent"] = new { kind = "parentage", person = parent, related = new[] { grandson }, certainty = "HYPOTHESE" } }),
            ("record_life_event", new() { ["lifeEvent"] = new { kind = "birth", person = grandson, certainty = "HYPOTHESE", location = new { place } } }),
            ("correct_life_event", new() { ["id"] = birth, ["lifeEvent"] = Birth(child) }),
            ("correct_life_event", new() { ["id"] = birth, ["lifeEvent"] = Birth(grandson) }),
            ("prefer_life_event", new() { ["id"] = birth }),
            ("rule_out_life_event", new() { ["id"] = birth, ["reason"] = reason }),
            ("reopen_life_event", new() { ["id"] = ruledOut }),
            ("withdraw_life_event", new() { ["id"] = birth, ["reason"] = reason }),
            ("correct_place", new() { ["id"] = place, ["place"] = Place }),
            ("record_participant", new() { ["participant"] = Witness(birth) }),
            ("correct_participant", new() { ["id"] = participant, ["participant"] = Witness(birth) }),
            ("withdraw_participant", new() { ["id"] = participant, ["reason"] = reason }),
            ("attach_evidence", new() { ["evidence"] = Evidence(birth, source, "context") }),
            ("withdraw_evidence", new() { ["evidence"] = Evidence(birth, source), ["reason"] = reason }),
            ("preserve_documentary_reference", new() { ["reference"] = new { kind = "source_link", sourceId = source, title = "Lien", reference = "https://example.com" } }),
            ("start_document_upload", new() { ["sourceId"] = source, ["title"] = "Pièce", ["reference"] = "1" }),
            ("withdraw_document", new() { ["id"] = document, ["reason"] = reason }),
        ];

        foreach (var (tool, arguments) in attempts)
        {
            var (isError, text) = await Call(graceAssistant, tool, arguments);
            isError.Should().BeTrue($"{tool} must be refused, but answered {text}");
            text.Should().Contain("_missing", $"{tool} must not tell another tree apart from nothing");
        }
        var report = await Succeed(graceAssistant, "apply_genealogy_batch", new()
        {
            ["batch"] = new { batchKey = "intrusion", lifeEvents = new[] { new { key = "a", lifeEvent = Birth(child) } } },
            ["dryRun"] = false,
        });
        JsonDocument.Parse(report).RootElement.GetProperty("rejected").GetInt32().Should().Be(1);
        (await grace.PutAsync($"/api/genealogy/documents/{ticket}/upload", new ByteArrayContent(Pdf))).StatusCode.Should().Be(HttpStatusCode.NotFound);

        // These only ever add to the tree of whoever calls them, without naming anything that exists.
        string[] additions = ["create_person", "create_source", "record_place", "record_certainty"];
        string[] reads = ["whoami", "get_genealogy_vocabulary", "search_genealogy", "read_person"];
        Tools().Should().BeEquivalentTo([.. attempts.Select(attempt => attempt.Tool).Distinct(), .. additions, .. reads, "apply_genealogy_batch"],
            "a new tool must be tried here against the tree of another account");
        (await ada.GetStringAsync("/api/genealogy/tree")).Should().Be(before);
        (await ada.GetAsync($"/api/genealogy/documents/{document}")).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task What_someone_adds_stays_out_of_the_other_trees()
    {
        var before = await ada.GetStringAsync("/api/genealogy/tree");

        await Succeed(graceAssistant, "create_person", Person("Personne de Grace"));
        await Succeed(graceAssistant, "record_certainty", new() { ["code"] = "HYPOTHESE", ["label"] = "Autre sens", ["definition"] = "Autre.", ["order"] = 9 });

        (await ada.GetStringAsync("/api/genealogy/tree")).Should().Be(before);
        (await grace.GetStringAsync("/api/genealogy/tree")).Should().Contain("Personne de Grace").And.Contain("Autre sens");
    }

    [Fact]
    public void Every_genealogy_endpoint_requires_an_account()
    {
        var endpoints = factory.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()
            .Where(endpoint => endpoint.RoutePattern.RawText!.StartsWith("/api/genealogy/", StringComparison.Ordinal)).ToArray();

        endpoints.Should().NotBeEmpty().And.OnlyContain(endpoint => endpoint.Metadata.OfType<IAuthorizeData>().Any());
    }

    private static readonly object Place = new { name = "Ville Secret", kind = "commune" };

    private static Dictionary<string, object?> Person(string name) =>
        new() { ["name"] = name, ["recordKind"] = "person", ["privacy"] = "historical" };

    private static object Birth(Guid person) => new { kind = "birth", person, certainty = "HYPOTHESE" };

    private static object Witness(Guid lifeEvent) => new { lifeEvent, role = "witness", name = "Témoin Secret" };

    private static object Evidence(Guid lifeEvent, Guid source, string role = "supports") => new { lifeEvent, source, role };

    private static IEnumerable<string> Tools() => typeof(GenealogyTools).Assembly.GetTypes()
        .Where(type => type.GetCustomAttribute<McpServerToolTypeAttribute>() is not null)
        .SelectMany(type => type.GetMethods()).Select(method => method.GetCustomAttribute<McpServerToolAttribute>()?.Name).OfType<string>();

    private async Task<Guid> StartUpload() => JsonDocument.Parse(await Succeed(adaAssistant, "start_document_upload",
        new() { ["sourceId"] = source, ["title"] = "Pièce Secret", ["reference"] = "1" })).RootElement.GetProperty("ticket").GetGuid();

    private async Task<Guid> Create(string tool, Dictionary<string, object?> arguments) =>
        JsonDocument.Parse(await Succeed(adaAssistant, tool, arguments)).RootElement.GetProperty("id").GetGuid();

    private static async Task<string> Succeed(McpClient assistant, string tool, Dictionary<string, object?> arguments)
    {
        var (isError, text) = await Call(assistant, tool, arguments);
        isError.Should().BeFalse(text);
        return text;
    }

    private static async Task<(bool IsError, string Text)> Call(McpClient assistant, string tool, Dictionary<string, object?> arguments)
    {
        var result = await assistant.CallToolAsync(tool, arguments);
        return (result.IsError ?? false, string.Join("\n", result.Content.OfType<TextContentBlock>().Select(block => block.Text)));
    }

    private async Task<McpClient> Connect(HttpClient holder)
    {
        var http = factory.CreateClient();
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", (await new OAuthClient().Tokens(holder)).AccessToken);
        return await McpClient.CreateAsync(new HttpClientTransport(
            new HttpClientTransportOptions { Endpoint = new Uri(http.BaseAddress!, "/mcp"), TransportMode = HttpTransportMode.StreamableHttp }, http));
    }
}
