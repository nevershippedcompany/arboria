using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using FluentAssertions;
using Genealogie.Api.Accounts;
using Genealogie.Api.Sharing;
using Genealogie.Api.Tests.Shared;
using Genealogie.Application.Genealogy;
using Genealogie.Domain.Accounts;
using Genealogie.Domain.Genealogy;
using Microsoft.Extensions.DependencyInjection;

namespace Genealogie.Api.Tests.Sharing;

public sealed class SharingEndpointsTests : IDisposable
{
    private readonly ApiFactory factory = new();

    public void Dispose() => factory.Dispose();

    [Fact]
    public async Task A_link_shows_everything_its_owner_reads_without_an_account()
    {
        using var client = await factory.CreateSignedInClient("ada@example.com");
        var document = await RecordPrivateTree(client);
        using var visitor = Visitor(KeyOf(await Create(client)));

        var shared = await visitor.GetStringAsync("/api/shared/tree");

        shared.Should().Be(await client.GetStringAsync("/api/genealogy/tree"))
            .And.Contain("Personne Vivante").And.Contain("Note fictive");
        using var download = await visitor.GetAsync($"/api/shared/documents/{document}");
        (await download.Content.ReadAsByteArrayAsync()).Should().Equal(Pdf);
        download.Content.Headers.ContentDisposition!.DispositionType.Should().Be("attachment");
        download.Headers.GetValues("Content-Security-Policy").Single().Should().Contain("sandbox");
    }

    [Fact]
    public async Task A_revoked_link_closes_the_tree_and_its_documents_at_once()
    {
        using var client = await factory.CreateSignedInClient("ada@example.com");
        var document = await RecordPrivateTree(client);
        var created = await Create(client);
        using var visitor = Visitor(KeyOf(created));
        (await visitor.GetAsync("/api/shared/tree")).StatusCode.Should().Be(HttpStatusCode.OK);

        (await client.DeleteAsync($"/api/share-links/{created.Link.Id}")).StatusCode.Should().Be(HttpStatusCode.NoContent);

        (await visitor.GetAsync("/api/shared/tree")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await visitor.GetAsync($"/api/shared/documents/{document}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await client.GetFromJsonAsync<ShareLinkResponse[]>("/api/share-links")).Should().BeEmpty();
    }

    [Fact]
    public async Task Nothing_is_shared_without_the_key_of_a_link()
    {
        using var client = await factory.CreateSignedInClient("ada@example.com");
        var created = await Create(client);
        using var withoutKey = factory.CreateClient();
        using var guessed = Visitor($"{created.Link.Id}.guess");

        foreach (var visitor in new[] { withoutKey, guessed })
        {
            using var response = await visitor.GetAsync("/api/shared/tree");
            response.StatusCode.Should().Be(HttpStatusCode.NotFound);
            (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString().Should().Be("share_link.not_found");
        }
    }

    [Fact]
    public async Task The_key_of_a_link_opens_nothing_else()
    {
        using var client = await factory.CreateSignedInClient("ada@example.com");
        var key = KeyOf(await Create(client));
        using var visitor = Visitor(key);
        visitor.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", key);

        foreach (var address in new[] { "/api/genealogy/tree", "/api/share-links", "/api/accounts/me" })
        {
            (await visitor.GetAsync(address)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        }
    }

    [Fact]
    public async Task Everyone_manages_the_links_to_their_own_tree_only()
    {
        using var client = await factory.CreateSignedInClient("ada@example.com");
        using var other = await factory.CreateSignedInClient("grace@example.com");
        using var anonymous = factory.CreateClient();
        await RecordPrivateTree(client);
        var link = $"/api/share-links/{(await Create(client)).Link.Id}";

        (await other.GetFromJsonAsync<ShareLinkResponse[]>("/api/share-links")).Should().BeEmpty();
        (await other.DeleteAsync(link)).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await anonymous.GetAsync("/api/share-links")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await anonymous.DeleteAsync(link)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await client.GetFromJsonAsync<ShareLinkResponse[]>("/api/share-links")).Should().ContainSingle();

        using var visitor = Visitor(KeyOf(await Create(other)));
        (await visitor.GetStringAsync("/api/shared/tree")).Should().NotContain("Personne Vivante");
    }

    [Fact]
    public async Task A_link_opens_no_document_of_another_tree()
    {
        using var client = await factory.CreateSignedInClient("ada@example.com");
        using var other = await factory.CreateSignedInClient("grace@example.com");
        var document = await RecordPrivateTree(client);
        using var visitor = Visitor(KeyOf(await Create(other)));

        (await visitor.GetAsync($"/api/shared/documents/{document}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task An_assistant_acting_for_a_holder_cannot_manage_links()
    {
        using var client = await factory.CreateSignedInClient("ada@example.com");
        using var assistant = factory.CreateClient();
        assistant.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", (await new OAuthClient().Tokens(client)).AccessToken);

        (await assistant.PostAsJsonAsync("/api/share-links", new ShareLinkRequest("Moi"))).StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task A_link_without_a_label_is_refused()
    {
        using var client = await factory.CreateSignedInClient("ada@example.com");

        using var response = await client.PostAsJsonAsync("/api/share-links", new ShareLinkRequest(" "));

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).Should().Contain("share_link.invalid_label");
    }

    [Fact]
    public async Task The_journal_never_holds_the_secret_and_protects_the_label_under_a_key_of_the_link()
    {
        using var client = await factory.CreateSignedInClient("ada@example.com");
        var created = await Create(client);

        var stored = (await File.ReadAllLinesAsync(factory.Journal)).Single(line => line.Contains("ShareLinkCreated"));

        stored.Should().NotContain(KeyOf(created).Split('.')[1]);
        JsonDocument.Parse(stored).RootElement.GetProperty("dataSubject").GetGuid().Should().Be(created.Link.Id);
    }

    private static readonly byte[] Pdf = Encoding.ASCII.GetBytes("%PDF-1.4\nfictive\n%%EOF");

    /// <summary>A living person, a note and the document of a private source.</summary>
    private async Task<Guid> RecordPrivateTree(HttpClient holder)
    {
        var owner = new AccountId((await holder.GetFromJsonAsync<AccountResponse>("/api/accounts/me"))!.Id);
        using var scope = factory.Services.CreateScope();
        var services = scope.ServiceProvider;
        (await services.GetRequiredService<RecordPerson>().Execute(new RecordPersonCommand(owner,
            new Person(Guid.Empty, "Personne Vivante", "person", "private_only", "Note fictive"), IsCorrection: false), CancellationToken.None)).ShouldSucceed();
        var source = (await services.GetRequiredService<RecordSource>().Execute(new RecordSourceCommand(owner,
            new Source(Guid.Empty, "Source Fictive", "civil_record", "private")), CancellationToken.None)).ShouldSucceed();
        var ticket = (await services.GetRequiredService<StartTransfer>().Execute(owner,
            new DocumentDraft(source, "Pièce fictive", "Exemple"), CancellationToken.None)).ShouldSucceed();
        return (await services.GetRequiredService<ReceiveTransfer>().Execute(
            owner, ticket.Ticket, "acte.pdf", Pdf, CancellationToken.None)).ShouldSucceed().Id;
    }

    private static async Task<CreatedShareLinkResponse> Create(HttpClient client)
    {
        using var response = await client.PostAsJsonAsync("/api/share-links", new ShareLinkRequest("Cousins"));
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<CreatedShareLinkResponse>())!;
    }

    private static string KeyOf(CreatedShareLinkResponse created)
    {
        created.Url.Should().StartWith($"{ApiFactory.PublicUrl}/shared-tree#");
        return new Uri(created.Url).Fragment[1..];
    }

    private HttpClient Visitor(string key)
    {
        var visitor = factory.CreateClient();
        visitor.DefaultRequestHeaders.Add(SharingEndpoints.KeyHeader, key);
        return visitor;
    }
}
