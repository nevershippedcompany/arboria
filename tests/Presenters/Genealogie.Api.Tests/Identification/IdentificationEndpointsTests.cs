using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using Genealogie.Api.Accounts;
using Genealogie.Api.Identification;
using Genealogie.Api.Tests.Shared;
using Genealogie.Application.Genealogy;
using Genealogie.Domain.Accounts;
using Genealogie.Domain.Genealogy;
using Microsoft.Extensions.DependencyInjection;

namespace Genealogie.Api.Tests.Identification;

public sealed class IdentificationEndpointsTests : IDisposable
{
    private const string Address = "/api/accounts/me/person";
    private readonly ApiFactory factory = new();

    public void Dispose() => factory.Dispose();

    [Fact]
    public async Task An_account_holder_says_who_they_are_and_takes_it_back()
    {
        using var client = await factory.CreateSignedInClient("ada@example.com");
        var person = await Record(client);

        (await client.PutAsJsonAsync(Address, new IdentificationRequest(person))).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await client.GetFromJsonAsync<IdentificationResponse>(Address)).Should().Be(new IdentificationResponse(person, "Personne Fictive"));

        (await client.DeleteAsync(Address)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await client.GetFromJsonAsync<IdentificationResponse>(Address))!.PersonId.Should().BeNull();
    }

    [Fact]
    public async Task Someone_learns_nothing_about_a_person_of_another_tree()
    {
        using var client = await factory.CreateSignedInClient("ada@example.com");
        using var other = await factory.CreateSignedInClient("grace@example.com");

        foreach (var person in new[] { await Record(client), Guid.NewGuid() })
        {
            using var response = await other.PutAsJsonAsync(Address, new IdentificationRequest(person));
            response.StatusCode.Should().Be(HttpStatusCode.NotFound);
            (await response.Content.ReadAsStringAsync()).Should().Contain("identification.person_not_found");
        }
    }

    [Fact]
    public async Task Without_a_session_of_the_web_client_nobody_can_say_who_they_are()
    {
        using var client = await factory.CreateSignedInClient("ada@example.com");
        using var anonymous = factory.CreateClient();
        using var assistant = factory.CreateClient();
        assistant.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", (await new OAuthClient().Tokens(client)).AccessToken);
        var request = new IdentificationRequest(await Record(client));

        (await anonymous.PutAsJsonAsync(Address, request)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await assistant.PutAsJsonAsync(Address, request)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task The_journal_protects_who_a_holder_is_under_the_key_of_their_account()
    {
        using var client = await factory.CreateSignedInClient("ada@example.com");
        var account = (await client.GetFromJsonAsync<AccountResponse>("/api/accounts/me"))!;
        var person = await Record(client);
        (await client.PutAsJsonAsync(Address, new IdentificationRequest(person))).EnsureSuccessStatusCode();

        var stored = (await File.ReadAllLinesAsync(factory.Journal)).Single(line => line.Contains("AccountIdentified"));

        JsonDocument.Parse(stored).RootElement.GetProperty("dataSubject").GetGuid().Should().Be(account.Id);
    }

    private async Task<Guid> Record(HttpClient holder)
    {
        var owner = new AccountId((await holder.GetFromJsonAsync<AccountResponse>("/api/accounts/me"))!.Id);
        using var scope = factory.Services.CreateScope();
        return (await scope.ServiceProvider.GetRequiredService<RecordPerson>().Execute(
            new RecordPersonCommand(owner, new Person(Guid.Empty, "Personne Fictive", "person", "private_only"), IsCorrection: false),
            CancellationToken.None)).ShouldSucceed();
    }
}
