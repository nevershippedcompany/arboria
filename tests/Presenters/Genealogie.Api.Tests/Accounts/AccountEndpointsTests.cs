using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using Genealogie.Api.Accounts;
using Genealogie.Api.Tests.Shared;

namespace Genealogie.Api.Tests.Accounts;

public sealed class AccountEndpointsTests : IDisposable
{
    private readonly ApiFactory factory = new();
    private readonly HttpClient client;

    public AccountEndpointsTests() => client = factory.CreateClient();

    public void Dispose()
    {
        client.Dispose();
        factory.Dispose();
    }

    [Fact]
    public async Task Registering_with_the_emailed_code_opens_a_session()
    {
        var session = await Register("ada@example.com", "Ada");

        session.Account.Should().BeEquivalentTo(new { Email = "ada@example.com", Name = "Ada" });
        session.AccessToken.Should().NotBeNullOrWhiteSpace();
        session.SessionKey.Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task The_access_token_identifies_the_account_holder()
    {
        var session = await Register("ada@example.com", "Ada");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", session.AccessToken);

        var account = await client.GetFromJsonAsync<AccountResponse>("/api/accounts/me");

        account.Should().Be(session.Account);
    }

    [Fact]
    public async Task The_current_account_requires_an_access_token()
    {
        (await client.GetAsync(new Uri("/api/accounts/me", UriKind.Relative))).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Logging_in_with_the_emailed_code_opens_a_session()
    {
        var registered = await Register("ada@example.com", "Ada");

        var login = await Accepted(await client.PostAsJsonAsync("/api/logins", new LoginRequest("ada@example.com")));
        var session = await Confirm($"/api/logins/{login.VerificationId}/confirmation", factory.Codes.LastCodeSentTo("ada@example.com"));

        session.Account.Should().Be(registered.Account);
    }

    [Fact]
    public async Task The_session_key_renews_the_session_with_a_new_access_token_and_key()
    {
        var registered = await Register("ada@example.com", "Ada");

        var response = await client.PostAsJsonAsync("/api/sessions/renewal", new SessionKeyRequest(registered.SessionKey));

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var renewed = (await response.Content.ReadFromJsonAsync<SessionResponse>())!;
        renewed.Account.Should().Be(registered.Account);
        renewed.SessionKey.Should().NotBe(registered.SessionKey);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", renewed.AccessToken);
        (await client.GetFromJsonAsync<AccountResponse>("/api/accounts/me")).Should().Be(registered.Account);
    }

    [Fact]
    public async Task A_session_key_already_used_is_unauthorized()
    {
        var registered = await Register("ada@example.com", "Ada");
        await client.PostAsJsonAsync("/api/sessions/renewal", new SessionKeyRequest(registered.SessionKey));

        var response = await client.PostAsJsonAsync("/api/sessions/renewal", new SessionKeyRequest(registered.SessionKey));

        await ShouldBeProblem(response, HttpStatusCode.Unauthorized, "session.ended");
    }

    [Fact]
    public async Task A_malformed_session_key_is_unauthorized()
    {
        var response = await client.PostAsJsonAsync("/api/sessions/renewal", new SessionKeyRequest("not-a-key"));

        await ShouldBeProblem(response, HttpStatusCode.Unauthorized, "session.ended");
    }

    [Fact]
    public async Task A_closed_session_can_no_longer_be_renewed()
    {
        var registered = await Register("ada@example.com", "Ada");

        var closure = await client.PostAsJsonAsync("/api/sessions/closure", new SessionKeyRequest(registered.SessionKey));

        closure.StatusCode.Should().Be(HttpStatusCode.NoContent);
        var renewal = await client.PostAsJsonAsync("/api/sessions/renewal", new SessionKeyRequest(registered.SessionKey));
        await ShouldBeProblem(renewal, HttpStatusCode.Unauthorized, "session.ended");
    }

    [Fact]
    public async Task An_invalid_email_address_is_a_bad_request()
    {
        var response = await client.PostAsJsonAsync("/api/registrations", new RegistrationRequest("not-an-email", "Ada"));

        await ShouldBeProblem(response, HttpStatusCode.BadRequest, "account.invalid_email_address");
    }

    [Fact]
    public async Task Registering_an_email_address_twice_is_a_conflict()
    {
        await Register("ada@example.com", "Ada");

        var response = await client.PostAsJsonAsync("/api/registrations", new RegistrationRequest("ada@example.com", "Ada"));

        await ShouldBeProblem(response, HttpStatusCode.Conflict, "account.email_already_registered");
    }

    [Fact]
    public async Task Logging_in_without_an_account_is_not_found()
    {
        var response = await client.PostAsJsonAsync("/api/logins", new LoginRequest("nobody@example.com"));

        await ShouldBeProblem(response, HttpStatusCode.NotFound, "account.not_found");
    }

    [Fact]
    public async Task A_wrong_code_is_a_bad_request()
    {
        var registration = await Accepted(await client.PostAsJsonAsync("/api/registrations", new RegistrationRequest("ada@example.com", "Ada")));
        var wrongCode = factory.Codes.LastCodeSentTo("ada@example.com") == "000000" ? "111111" : "000000";

        var response = await client.PostAsJsonAsync($"/api/registrations/{registration.VerificationId}/confirmation", new CodeConfirmationRequest(wrongCode));

        await ShouldBeProblem(response, HttpStatusCode.BadRequest, "verification.wrong_code");
    }

    private async Task<SessionResponse> Register(string email, string name)
    {
        var registration = await Accepted(await client.PostAsJsonAsync("/api/registrations", new RegistrationRequest(email, name)));
        return await Confirm($"/api/registrations/{registration.VerificationId}/confirmation", factory.Codes.LastCodeSentTo(email));
    }

    private async Task<SessionResponse> Confirm(string uri, string code)
    {
        var response = await client.PostAsJsonAsync(uri, new CodeConfirmationRequest(code));
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        return (await response.Content.ReadFromJsonAsync<SessionResponse>())!;
    }

    private static async Task<VerificationResponse> Accepted(HttpResponseMessage response)
    {
        response.StatusCode.Should().Be(HttpStatusCode.Accepted);
        return (await response.Content.ReadFromJsonAsync<VerificationResponse>())!;
    }

    private static async Task ShouldBeProblem(HttpResponseMessage response, HttpStatusCode status, string code)
    {
        response.StatusCode.Should().Be(status);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        problem.GetProperty("code").GetString().Should().Be(code);
    }
}
