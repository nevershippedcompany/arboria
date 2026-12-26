using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Genealogie.Api.Tests.Shared;
using Genealogie.Application.Genealogy;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

namespace Genealogie.Api.Tests.Genealogy;

public sealed class PrivateGenealogyTests
{
    [Fact]
    public async Task The_anonymous_tree_request_is_rejected()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/genealogy/tree")).StatusCode);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Concurrent_parentage_commands_can_only_create_one_edge(bool duplicate)
    {
        using var factory = new ApiFactory(synchronizeParentageAppends: true);
        using var client = await factory.CreateSignedInClient("ada@example.com");
        await using var firstClient = await Connect(factory, client);
        await using var secondClient = await Connect(factory, client);
        await RecordCertainties(firstClient);
        var first = await CreatePerson(firstClient, "Personne Fictive 01");
        var second = await CreatePerson(firstClient, "Personne Fictive 02");

        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var responses = await Task.WhenAll(
            firstClient.CallToolAsync("record_life_event", Edge(first, second), cancellationToken: deadline.Token).AsTask(),
            secondClient.CallToolAsync("record_life_event", duplicate ? Edge(first, second) : Edge(second, first), cancellationToken: deadline.Token).AsTask());

        Assert.Single(responses, response => response.IsError != true);
        Assert.Contains(duplicate ? "genealogy.duplicate_parentage" : "genealogy.ancestry_cycle",
            ReadText(responses.Single(response => response.IsError == true)));
    }

    [Fact]
    public async Task Uploaded_document_is_private_encrypted_and_downloaded_as_attachment()
    {
        using var factory = new ApiFactory();
        using var client = await factory.CreateSignedInClient("ada@example.com");
        using var stranger = await factory.CreateSignedInClient("grace@example.com");
        await using var mcp = await Connect(factory, client);
        await RecordCertainties(mcp);
        var source = await Call(mcp, "create_source", new()
        {
            ["source"] = new { title = "Source Fictive", kind = "acte", accessLevel = "private" },
        });
        var ticket = (await Call(mcp, "start_document_upload", new()
        {
            ["sourceId"] = source.GetProperty("id").GetGuid(),
            ["title"] = "Pièce fictive",
            ["reference"] = "Exemple",
        })).GetProperty("ticket").GetGuid();

        using var refused = await client.PutAsync($"/api/genealogy/documents/{ticket}/upload", new ByteArrayContent("non-image"u8.ToArray()));
        Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
        var png = Png;
        using var upload = new ByteArrayContent(png);
        upload.Headers.Add("X-Document-Filename", "../archive.html");
        using var stored = await client.PutAsync($"/api/genealogy/documents/{ticket}/upload", upload);
        Assert.True(stored.IsSuccessStatusCode, await stored.Content.ReadAsStringAsync());
        using var download = await client.GetAsync($"/api/genealogy/documents/{ticket}");
        Assert.Equal(png, await download.Content.ReadAsByteArrayAsync());
        Assert.Equal("attachment", download.Content.Headers.ContentDisposition!.DispositionType);
        Assert.Equal("archive.png", download.Content.Headers.ContentDisposition.FileName);
        Assert.Equal("nosniff", download.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Contains("sandbox", download.Headers.GetValues("Content-Security-Policy").Single());
        Assert.NotEqual(png, await File.ReadAllBytesAsync(Path.Combine(factory.DocumentDirectory, $"{ticket:N}.bin")));
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.GetAsync($"/api/genealogy/documents/{ticket}")).StatusCode);
    }

    [Fact]
    public async Task A_ticket_leads_its_holder_to_a_page_that_says_what_to_send_until_it_is_used()
    {
        using var factory = new ApiFactory();
        using var client = await factory.CreateSignedInClient("ada@example.com");
        using var other = await factory.CreateSignedInClient("nobody@example.com");
        using var stranger = await factory.CreateSignedInClient("grace@example.com");
        await using var mcp = await Connect(factory, client);
        var ticket = await StartDocument(mcp);
        var id = ticket.GetProperty("ticket").GetGuid();
        var address = $"/api/genealogy/documents/{id}/upload";

        var pending = await client.GetFromJsonAsync<JsonElement>(address);

        Assert.Equal($"{ApiFactory.PublicUrl}/upload/{id}", ticket.GetProperty("uploadPage").GetString());
        Assert.Equal("Source Fictive", pending.GetProperty("sourceTitle").GetString());
        Assert.Equal("Pièce fictive", pending.GetProperty("title").GetString());
        Assert.False((await other.GetAsync(address)).IsSuccessStatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.GetAsync(address)).StatusCode);
        (await client.PutAsync(address, new ByteArrayContent(Png))).EnsureSuccessStatusCode();
        Assert.False((await client.GetAsync(address)).IsSuccessStatusCode);
    }

    [Fact]
    public async Task A_withdrawn_document_is_erased_and_no_longer_listed()
    {
        using var factory = new ApiFactory();
        using var client = await factory.CreateSignedInClient("ada@example.com");
        await using var mcp = await Connect(factory, client);
        var id = (await StartDocument(mcp)).GetProperty("ticket").GetGuid();
        (await client.PutAsync($"/api/genealogy/documents/{id}/upload", new ByteArrayContent(Png))).EnsureSuccessStatusCode();
        var found = await Call(mcp, "search_genealogy", new() { ["query"] = "fictive" });
        Assert.Equal(id, found.GetProperty("sources")[0].GetProperty("documents")[0].GetProperty("id").GetGuid());

        var withoutReason = await mcp.CallToolAsync("withdraw_document", new Dictionary<string, object?> { ["id"] = id, ["reason"] = " " });
        Assert.Contains("genealogy.reason_missing", ReadText(withoutReason));
        Assert.Single(Directory.GetFiles(factory.DocumentDirectory));
        await Call(mcp, "withdraw_document", new() { ["id"] = id, ["reason"] = "Mauvais fichier." });

        Assert.Empty(Directory.GetFiles(factory.DocumentDirectory));
        Assert.Empty((await factory.Replay(client)).Documents);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/genealogy/documents/{id}")).StatusCode);
        var again = await mcp.CallToolAsync("withdraw_document", new Dictionary<string, object?> { ["id"] = id, ["reason"] = "Encore." });
        Assert.Contains("genealogy.document_missing", ReadText(again));
    }

    [Fact]
    public async Task Corrections_and_withdrawals_survive_a_journal_replay()
    {
        using var factory = new ApiFactory();
        using var client = await factory.CreateSignedInClient("ada@example.com");
        await using var mcp = await Connect(factory, client);
        await RecordCertainties(mcp);
        var first = await CreatePerson(mcp, "Personne Fictive 01");
        var second = await CreatePerson(mcp, "Personne Fictive 02");
        var parentage = (await Call(mcp, "record_life_event", Edge(first, second))).GetProperty("id").GetGuid();

        var correction = Edge(first, second, "DIVERGENCE");
        correction["id"] = parentage;
        await Call(mcp, "correct_life_event", correction);
        await Call(mcp, "withdraw_life_event", new() { ["id"] = parentage, ["reason"] = "Erreur de saisie." });
        var live = await client.GetFromJsonAsync<Tree>("/api/genealogy/tree");

        var replay = await factory.Replay(client);

        Assert.Equal(JsonSerializer.Serialize(live), JsonSerializer.Serialize(replay));
        Assert.Empty(replay.LifeEvents);
        Assert.Equal(2, replay.People.Count);
    }

    [Fact]
    public async Task A_structured_batch_is_previewed_applied_once_and_kept_after_a_replay()
    {
        using var factory = new ApiFactory();
        using var client = await factory.CreateSignedInClient("ada@example.com");
        await using var mcp = await Connect(factory, client);
        await RecordCertainties(mcp);
        var batch = new Dictionary<string, object?>
        {
            ["batchKey"] = "recette-mcp",
            ["people"] = new object[]
            {
                new { key = "a", name = "Personne Fictive A", recordKind = "person", privacy = "historical" },
                new { key = "b", name = "Personne Fictive B", recordKind = "person", privacy = "historical" },
            },
            ["lifeEvents"] = new object[]
            {
                new { key = "a-b", lifeEvent = new { kind = "parentage", person = "a", related = new[] { "b" }, certainty = "HYPOTHESE" } },
                new { key = "b-b", lifeEvent = new { kind = "parentage", person = "b", related = new[] { "b" }, certainty = "HYPOTHESE" } },
            },
        };

        var preview = await Call(mcp, "apply_genealogy_batch", new() { ["batch"] = batch });
        Assert.Empty((await factory.Replay(client)).People);
        var applied = await Call(mcp, "apply_genealogy_batch", new() { ["batch"] = batch, ["dryRun"] = false });
        var again = await Call(mcp, "apply_genealogy_batch", new() { ["batch"] = batch, ["dryRun"] = false });

        Assert.True(preview.GetProperty("dryRun").GetBoolean());
        Assert.Equal(3, preview.GetProperty("created").GetInt32());
        Assert.Equal(3, applied.GetProperty("created").GetInt32());
        Assert.Equal("genealogy.self_parentage", applied.GetProperty("items").EnumerateArray()
            .Single(item => item.GetProperty("key").GetString() == "b-b").GetProperty("error").GetString());
        Assert.Equal(0, again.GetProperty("created").GetInt32());
        Assert.Equal(3, again.GetProperty("unchanged").GetInt32());
        var replay = await factory.Replay(client);
        Assert.Equal(2, replay.People.Count);
        Assert.Single(replay.LifeEvents);
    }

    [Fact]
    public async Task The_vocabulary_shows_the_certainty_levels_once_the_holder_records_them()
    {
        using var factory = new ApiFactory();
        using var client = await factory.CreateSignedInClient("ada@example.com");
        using var stranger = await factory.CreateSignedInClient("grace@example.com");
        await using var mcp = await Connect(factory, client);
        await using var otherMcp = await Connect(factory, stranger);

        var before = await Call(mcp, "get_genealogy_vocabulary");
        await RecordCertainties(mcp);
        var after = await Call(mcp, "get_genealogy_vocabulary");
        var elsewhere = await Call(otherMcp, "get_genealogy_vocabulary");

        Assert.Empty(before.GetProperty("certainties").EnumerateArray());
        Assert.Empty(elsewhere.GetProperty("certainties").EnumerateArray());
        Assert.Contains("record_certainty", before.GetProperty("certaintyNotice").GetString());
        Assert.Equal(["HYPOTHESE", "DIVERGENCE"], after.GetProperty("certainties").EnumerateArray().Select(level => level.GetProperty("code").GetString()));
        Assert.False(after.TryGetProperty("certaintyNotice", out var notice) && notice.ValueKind != JsonValueKind.Null);
        Assert.Contains(after.GetProperty("datePrecisions").EnumerateArray(), precision =>
            precision.GetProperty("code").GetString() == "approx_year" && precision.GetProperty("format").GetString() == "yyyy");
        Assert.Contains(after.GetProperty("lifeEventKinds").EnumerateArray(), kind => kind.GetProperty("code").GetString() == "birth");
    }

    [Fact]
    public async Task Every_parameter_of_the_genealogy_tools_tells_the_assistant_what_it_accepts()
    {
        using var factory = new ApiFactory();
        using var client = await factory.CreateSignedInClient("ada@example.com");
        await using var mcp = await Connect(factory, client);

        var undescribed = (await mcp.ListToolsAsync())
            .Where(tool => tool.Name != "whoami")
            .SelectMany(tool => Undescribed(tool.Name, tool.JsonSchema))
            .ToArray();

        Assert.Empty(undescribed);
        var recordLifeEvent = (await mcp.ListToolsAsync()).Single(tool => tool.Name == "record_life_event").JsonSchema.GetRawText();
        Assert.Contains("approx_year (yyyy)", recordLifeEvent);
        Assert.Contains("birth, baptism, death, cremation, burial", recordLifeEvent);
    }

    [Fact]
    public async Task A_located_birth_with_its_witness_and_proof_is_read_back_with_the_person()
    {
        using var factory = new ApiFactory();
        using var client = await factory.CreateSignedInClient("ada@example.com");
        await using var mcp = await Connect(factory, client);
        await RecordCertainties(mcp);
        var person = await CreatePerson(mcp, "Personne Fictive 01");
        var place = (await Call(mcp, "record_place", new()
        {
            ["place"] = new { name = "Évry-Exemple", kind = "commune", within = "France", latitude = 48.5, longitude = -0.5, pointPrecision = "commune" },
        })).GetProperty("id").GetGuid();
        var source = (await Call(mcp, "create_source", new()
        {
            ["source"] = new { title = "Source Fictive", kind = "civil_record", accessLevel = "public" },
        })).GetProperty("id").GetGuid();
        var birth = (await Call(mcp, "record_life_event", Birth(person, place))).GetProperty("id").GetGuid();
        await Call(mcp, "record_participant", new() { ["participant"] = new { lifeEvent = birth, role = "witness", name = "Témoin Fictif" } });
        var evidence = new { lifeEvent = birth, source, role = "supports", citation = "acte 12" };
        await Call(mcp, "attach_evidence", new() { ["evidence"] = evidence });

        var found = await Call(mcp, "search_genealogy", new() { ["query"] = "evry" });
        var read = await Call(mcp, "read_person", new() { ["personId"] = person });

        Assert.Equal(place, found.GetProperty("places").EnumerateArray().Single().GetProperty("id").GetGuid());
        Assert.True(read.GetProperty("lifeEvents").EnumerateArray().Single().GetProperty("isRetained").GetBoolean());
        Assert.Equal(-0.5, read.GetProperty("places").EnumerateArray().Single().GetProperty("longitude").GetDouble());
        Assert.Single(read.GetProperty("participants").EnumerateArray());
        Assert.Equal("acte 12", read.GetProperty("evidence").EnumerateArray().Single().GetProperty("citation").GetString());

        await Call(mcp, "withdraw_evidence", new() { ["evidence"] = evidence, ["reason"] = "Mauvais acte." });
        Assert.Empty((await factory.Replay(client)).Evidence);
    }

    [Fact]
    public async Task An_assistant_splits_a_name_into_its_parts_and_finds_the_person_by_their_other_given_names()
    {
        using var factory = new ApiFactory();
        using var client = await factory.CreateSignedInClient("ada@example.com");
        await using var mcp = await Connect(factory, client);
        var person = await CreatePerson(mcp, "Personne Marie Fictive");

        await Call(mcp, "correct_person", new()
        {
            ["id"] = person,
            ["givenName"] = "Personne",
            ["otherGivenNames"] = "Marie",
            ["surname"] = "Fictive",
            ["recordKind"] = "person",
            ["privacy"] = "historical",
        });

        var found = (await Call(mcp, "search_genealogy", new() { ["query"] = "marie fictive" })).GetProperty("people")[0];
        Assert.Equal("Personne Fictive", found.GetProperty("name").GetString());
        Assert.Equal("Fictive", found.GetProperty("surname").GetString());
    }

    [Fact]
    public async Task An_assistant_finds_someone_by_the_surname_they_used_through_a_union()
    {
        using var factory = new ApiFactory();
        using var client = await factory.CreateSignedInClient("ada@example.com");
        await using var mcp = await Connect(factory, client);
        await RecordCertainties(mcp);
        var spouse = await CreatePerson(mcp, "Conjoint Exemple");
        var person = (await Call(mcp, "create_person", new()
        {
            ["givenName"] = "Ada",
            ["surname"] = "Fictive",
            ["recordKind"] = "person",
            ["privacy"] = "historical",
        })).GetProperty("id").GetGuid();

        await Call(mcp, "record_life_event", new()
        {
            ["lifeEvent"] = new { kind = "union", type = "marriage", certainty = "HYPOTHESE", person = spouse, related = new[] { person }, partnerUsedSurname = " Exemple " },
        });

        var found = (await Call(mcp, "search_genealogy", new() { ["query"] = "ada exemple" })).GetProperty("people").EnumerateArray().Single();
        Assert.Equal("Ada Fictive", found.GetProperty("name").GetString());
        Assert.Equal("Exemple", found.GetProperty("usedSurnames")[0].GetString());
    }

    [Fact]
    public async Task A_refused_write_tells_the_assistant_the_accepted_values()
    {
        using var factory = new ApiFactory();
        using var client = await factory.CreateSignedInClient("ada@example.com");
        await using var mcp = await Connect(factory, client);
        var person = await CreatePerson(mcp, "Personne Fictive 01");

        var noCertainty = await mcp.CallToolAsync("record_life_event", Birth(person));
        var wrongKind = await mcp.CallToolAsync("create_person", new Dictionary<string, object?>
        {
            ["name"] = "Personne Fictive 02",
            ["recordKind"] = "human",
            ["privacy"] = "historical",
        });

        Assert.Contains("record_certainty", ReadText(noCertainty));
        Assert.Contains("person, unidentified_person, group, documentary_identity", ReadText(wrongKind));
    }

    private static readonly byte[] Png = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAACklEQVR4nGNgAAIAAAUAAen63NgAAAAASUVORK5CYII=");

    private static async Task<JsonElement> StartDocument(McpClient mcp)
    {
        var source = await Call(mcp, "create_source", new()
        {
            ["source"] = new { title = "Source Fictive", kind = "civil_record", accessLevel = "private" },
        });
        return await Call(mcp, "start_document_upload", new()
        {
            ["sourceId"] = source.GetProperty("id").GetGuid(),
            ["title"] = "Pièce fictive",
            ["reference"] = "Exemple",
        });
    }

    private static Dictionary<string, object?> Birth(Guid person, Guid? place = null) => new()
    {
        ["lifeEvent"] = new { kind = "birth", person, certainty = "HYPOTHESE", location = new { place, wording = "Ville-Exemple" } },
    };

    private static IEnumerable<string> Undescribed(string path, JsonElement schema)
    {
        if (schema.ValueKind != JsonValueKind.Object)
        {
            yield break;
        }
        if (schema.TryGetProperty("properties", out var properties))
        {
            foreach (var property in properties.EnumerateObject())
            {
                var value = property.Value;
                var described = value.TryGetProperty("description", out _);
                var nested = value.TryGetProperty("properties", out _)
                    || (value.TryGetProperty("items", out var items) && items.TryGetProperty("properties", out _));
                if (!described && !nested)
                {
                    yield return $"{path}.{property.Name}";
                }
                foreach (var inner in Undescribed($"{path}.{property.Name}", value))
                {
                    yield return inner;
                }
                if (value.TryGetProperty("items", out var elements))
                {
                    foreach (var inner in Undescribed($"{path}.{property.Name}[]", elements))
                    {
                        yield return inner;
                    }
                }
            }
        }
    }

    private static async Task RecordCertainties(McpClient client)
    {
        foreach (var (code, order) in new[] { ("HYPOTHESE", 1), ("DIVERGENCE", 2) })
        {
            await Call(client, "record_certainty", new()
            {
                ["code"] = code,
                ["label"] = code,
                ["definition"] = "Définition fictive.",
                ["order"] = order,
            });
        }
    }

    private static async Task<Guid> CreatePerson(McpClient client, string name) =>
        (await Call(client, "create_person", new() { ["name"] = name, ["recordKind"] = "person", ["privacy"] = "historical" }))
            .GetProperty("id").GetGuid();

    private static Dictionary<string, object?> Edge(Guid parent, Guid child, string certainty = "HYPOTHESE") =>
        new() { ["lifeEvent"] = new { kind = "parentage", person = parent, related = new[] { child }, certainty } };

    private static async Task<McpClient> Connect(ApiFactory factory, HttpClient holder)
    {
        var credentials = await new OAuthClient().Tokens(holder);
        var http = factory.CreateClient();
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", credentials.AccessToken);
        return await McpClient.CreateAsync(new HttpClientTransport(
            new HttpClientTransportOptions { Endpoint = new Uri(http.BaseAddress!, "/mcp"), TransportMode = HttpTransportMode.StreamableHttp }, http));
    }

    private static async Task<JsonElement> Call(McpClient client, string tool, Dictionary<string, object?>? arguments = null)
    {
        var result = await client.CallToolAsync(tool, arguments);
        var text = ReadText(result);
        Assert.False(result.IsError ?? false, text);
        return JsonSerializer.Deserialize<JsonElement>(text);
    }

    private static string ReadText(CallToolResult result) => string.Join("\n", result.Content.OfType<TextContentBlock>().Select(block => block.Text));
}
