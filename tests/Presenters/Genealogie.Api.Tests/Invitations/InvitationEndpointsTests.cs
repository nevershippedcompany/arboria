using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using Genealogie.Api.Accounts;
using Genealogie.Api.Invitations;
using Genealogie.Api.Tests.Shared;
using Genealogie.Application.Genealogy;
using Genealogie.Domain.Accounts;
using Genealogie.Domain.Genealogy;
using Microsoft.Extensions.DependencyInjection;

namespace Genealogie.Api.Tests.Invitations;

public sealed class InvitationEndpointsTests : IDisposable
{
    private readonly ApiFactory factory = new();

    public void Dispose() => factory.Dispose();

    [Fact]
    public async Task A_relative_invited_before_registering_reads_their_family_only()
    {
        using var holder = await factory.CreateSignedInClient("ada@example.com");
        var person = await RecordPerson(holder, "Grace Fictive");
        await RecordPerson(holder, "Inconnue Fictive");
        (await Invite(holder, person, "Grace@Example.com")).StatusCode.Should().Be(HttpStatusCode.OK);
        var sent = (await holder.GetFromJsonAsync<SentInvitationResponse[]>("/api/invitations"))!.Single();
        sent.Should().Be(new SentInvitationResponse(sent.Id, person, "Grace Fictive", "grace@example.com", sent.CreatedAt,
            IsAccepted: false, $"{ApiFactory.PublicUrl}/invitation"));

        (await CodeOf(await holder.PostAsync($"/api/invitations/{sent.Id}/email", null))).Should().Be("invitation.email_unavailable");

        using var relative = await factory.CreateSignedInClient("grace@example.com");
        var received = (await relative.GetFromJsonAsync<ReceivedInvitationResponse[]>("/api/received-invitations"))!.Single();
        received.Should().Be(new ReceivedInvitationResponse(sent.Id, "Ada", person, "Grace Fictive", IsAccepted: false));
        (await relative.PutAsync($"/api/received-invitations/{sent.Id}/acceptance", null)).StatusCode.Should().Be(HttpStatusCode.NoContent);

        (await relative.GetStringAsync($"/api/received-invitations/{sent.Id}/tree"))
            .Should().Contain("Grace Fictive").And.NotContain("Inconnue Fictive");
        (await relative.GetStringAsync("/api/genealogy/tree")).Should().NotContain("Grace Fictive");

        (await holder.DeleteAsync($"/api/invitations/{sent.Id}")).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await relative.GetAsync($"/api/received-invitations/{sent.Id}/tree")).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task A_refused_invitation_says_why()
    {
        using var holder = await factory.CreateSignedInClient("ada@example.com");
        var person = await RecordPerson(holder, "Grace Fictive");

        (await CodeOf(await Invite(holder, person, "nowhere"))).Should().Be("account.invalid_email_address");
        (await CodeOf(await Invite(holder, person, "ada@example.com"))).Should().Be("invitation.own_address");
        (await CodeOf(await Invite(holder, Guid.NewGuid(), "grace@example.com"))).Should().Be("invitation.person_not_found");
    }

    [Fact]
    public async Task Neither_a_stranger_nor_an_assistant_manages_invitations()
    {
        using var holder = await factory.CreateSignedInClient("ada@example.com");
        using var anonymous = factory.CreateClient();
        using var assistant = factory.CreateClient();
        assistant.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", (await new OAuthClient().Tokens(holder)).AccessToken);

        foreach (var address in new[] { "/api/invitations", "/api/received-invitations", $"/api/received-invitations/{Guid.NewGuid()}/tree" })
        {
            (await anonymous.GetAsync(address)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
            (await assistant.GetAsync(address)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        }
    }

    [Fact]
    public async Task The_journal_protects_the_address_under_a_key_of_the_invitation()
    {
        using var holder = await factory.CreateSignedInClient("ada@example.com");
        await Invite(holder, await RecordPerson(holder, "Grace Fictive"), "grace@example.com");
        var id = (await holder.GetFromJsonAsync<SentInvitationResponse[]>("/api/invitations"))!.Single().Id;

        var stored = JsonDocument.Parse((await File.ReadAllLinesAsync(factory.Journal)).Single(line => line.Contains("RelativeInvited"))).RootElement;

        stored.GetProperty("dataSubject").GetGuid().Should().Be(id);
        stored.GetProperty("tags").GetRawText().Should().NotContain("grace");
    }

    private static Task<HttpResponseMessage> Invite(HttpClient holder, Guid person, string email) =>
        holder.PostAsJsonAsync("/api/invitations", new InvitationRequest(person, email));

    private static async Task<string?> CodeOf(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString();

    private async Task<Guid> RecordPerson(HttpClient holder, string name)
    {
        var owner = new AccountId((await holder.GetFromJsonAsync<AccountResponse>("/api/accounts/me"))!.Id);
        using var scope = factory.Services.CreateScope();
        return (await scope.ServiceProvider.GetRequiredService<RecordPerson>().Execute(new RecordPersonCommand(owner,
            new Person(Guid.Empty, name, "person", "private_only"), IsCorrection: false), CancellationToken.None)).ShouldSucceed();
    }
}
