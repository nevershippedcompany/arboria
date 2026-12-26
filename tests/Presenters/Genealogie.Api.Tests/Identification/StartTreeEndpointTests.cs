using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using FluentAssertions;
using Genealogie.Api.Accounts;
using Genealogie.Api.Identification;
using Genealogie.Api.Tests.Shared;
using Genealogie.Application.Genealogy;

namespace Genealogie.Api.Tests.Identification;

public sealed class StartTreeEndpointTests : IDisposable
{
    private const string Address = "/api/accounts/me/person";
    private static readonly StartTreeRequest Ada = new("Ada", "Marie", "Exemple", "Fictive", new DateOnly(1990, 3, 14),
        new BirthplaceRequest(null, new CommuneRequest("Ville-Fictive", "Orne, France", "61999", 48.7, -0.5)));

    private readonly ApiFactory factory = new();

    public void Dispose() => factory.Dispose();

    [Fact]
    public async Task A_holder_starts_their_tree_and_finds_it_after_a_restart()
    {
        using var client = await factory.CreateSignedInClient("ada@example.com");

        var started = await client.PostAsJsonAsync(Address, Ada);

        started.StatusCode.Should().Be(HttpStatusCode.OK);
        var id = (await started.Content.ReadFromJsonAsync<StartedTreeResponse>())!.PersonId;
        (await client.GetFromJsonAsync<IdentificationResponse>(Address)).Should().Be(new IdentificationResponse(id, "Ada Fictive"));
        var tree = await factory.Replay(client);
        tree.People.Should().ContainSingle(person => person.Id == id);
        tree.Places.Should().ContainSingle(place => place.OfficialCode == "61999");
    }

    [Fact]
    public async Task A_tree_starts_only_once()
    {
        using var client = await factory.CreateSignedInClient("ada@example.com");
        (await client.PostAsJsonAsync(Address, Ada)).EnsureSuccessStatusCode();

        using var again = await client.PostAsJsonAsync(Address, Ada);

        again.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await again.Content.ReadAsStringAsync()).Should().Contain("identification.tree_already_started");
    }

    [Fact]
    public async Task Registering_with_both_names_gives_them_back()
    {
        using var client = factory.CreateClient();
        var registration = await client.PostAsJsonAsync("/api/registrations",
            new RegistrationRequest("ada@example.com", GivenName: "Ada", Surname: "Exemple"));
        var verification = (await registration.Content.ReadFromJsonAsync<VerificationResponse>())!;
        var confirmation = await client.PostAsJsonAsync($"/api/registrations/{verification.VerificationId}/confirmation",
            new CodeConfirmationRequest(factory.Codes.LastCodeSentTo("ada@example.com")));

        var account = (await confirmation.Content.ReadFromJsonAsync<SessionResponse>())!.Account;

        (account.Name, account.GivenName, account.Surname).Should().Be(("Ada Exemple", "Ada", "Exemple"));
    }

    [Fact]
    public async Task Communes_are_searched_by_signed_in_holders_only()
    {
        using var client = await factory.CreateSignedInClient("ada@example.com");
        using var anonymous = factory.CreateClient();

        var found = await client.GetFromJsonAsync<Commune[]>("/api/communes?search=61990");

        found.Should().ContainSingle().Which.Name.Should().Be("Ville-Fictive");
        (await client.GetFromJsonAsync<Commune[]>("/api/communes")).Should().BeEmpty();
        (await anonymous.GetAsync("/api/communes?search=61990")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task An_assistant_cannot_start_the_tree()
    {
        using var client = await factory.CreateSignedInClient("ada@example.com");
        using var assistant = factory.CreateClient();
        assistant.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", (await new OAuthClient().Tokens(client)).AccessToken);

        (await assistant.PostAsJsonAsync(Address, Ada)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }
}
