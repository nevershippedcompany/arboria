using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Genealogie.Cli.Sessions;

namespace Genealogie.Cli.Api;

/// <summary>Calls the Arboria API on behalf of the person logged in to it; a failure is raised as a <see cref="CliException"/>.</summary>
public sealed class GenealogieApi(HttpClient http, SessionStore sessions)
{
    public Uri Address => http.BaseAddress!;

    public Session? Session => sessions.Find(Address);

    public async Task<Guid> RequestLogin(string email, CancellationToken cancellationToken) =>
        (await Send<VerificationResponse>(HttpMethod.Post, "api/logins", JsonContent.Create(new LoginRequest(email)), authenticated: false, cancellationToken))
            .VerificationId;

    public async Task<Session> CompleteLogin(Guid verificationId, string code, CancellationToken cancellationToken)
    {
        var response = await Send<SessionResponse>(
            HttpMethod.Post,
            $"api/logins/{verificationId}/confirmation",
            JsonContent.Create(new CodeConfirmationRequest(code)),
            authenticated: false,
            cancellationToken);
        return Keep(response);
    }

    /// <summary>Ends the session on the API too, so that its key renews it no more, and forgets it.</summary>
    public async Task Logout(CancellationToken cancellationToken)
    {
        if (Session is { } session)
        {
            try
            {
                using var response = await Transmit(
                    new HttpRequestMessage(HttpMethod.Post, Relative("api/sessions/closure"))
                    {
                        Content = JsonContent.Create(new SessionKeyRequest(session.SessionKey)),
                    },
                    cancellationToken);
            }
            catch (CliException)
            {
                // Logging out must work offline too: the session then only ends once left unused long enough.
            }
        }

        sessions.Forget(Address);
    }

    public Task<AccountResponse> CurrentAccount(CancellationToken cancellationToken) =>
        Send<AccountResponse>(HttpMethod.Get, "api/accounts/me", content: null, authenticated: true, cancellationToken);

    public Task<IdentificationResponse> CurrentPerson(CancellationToken cancellationToken) =>
        Send<IdentificationResponse>(HttpMethod.Get, "api/accounts/me/person", content: null, authenticated: true, cancellationToken);

    internal async Task<JsonElement> Upload(Guid ticket, string filename, byte[] bytes, CancellationToken cancellationToken)
    {
        using var content = new ByteArrayContent(bytes);
        content.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        content.Headers.Add("X-Document-Filename", Uri.EscapeDataString(Path.GetFileName(filename)));
        return await Send<JsonElement>(HttpMethod.Put, $"api/genealogy/documents/{ticket}/upload",
            content, authenticated: true, cancellationToken);
    }

    private async Task<T> Send<T>(HttpMethod method, string path, HttpContent? content, bool authenticated, CancellationToken cancellationToken)
    {
        using var response = authenticated
            ? await SendAuthenticated(method, path, content, cancellationToken)
            : await Transmit(new HttpRequestMessage(method, Relative(path)) { Content = content }, cancellationToken);

        return response.IsSuccessStatusCode
            ? (await response.Content.ReadFromJsonAsync<T>(cancellationToken))!
            : throw await Failure(response, cancellationToken);
    }

    // An expired access token is refused: the session is then renewed and the request sent once more.
    private async Task<HttpResponseMessage> SendAuthenticated(HttpMethod method, string path, HttpContent? content, CancellationToken cancellationToken)
    {
        var session = Session ?? throw new CliException($"You are not logged in to {Address}: run `genealogie login <email>` first.");
        var response = await Transmit(Authorized(method, path, content, session), cancellationToken);
        if (response.StatusCode != HttpStatusCode.Unauthorized)
        {
            return response;
        }

        response.Dispose();
        return await Transmit(Authorized(method, path, content, await Renew(session, cancellationToken)), cancellationToken);
    }

    private async Task<Session> Renew(Session refused, CancellationToken cancellationToken)
    {
        using var renewal = await sessions.LockRenewal(cancellationToken);

        // Another command may have renewed the session meanwhile: its key has then already been swapped for the next.
        if (Session is { } current && current.SessionKey != refused.SessionKey)
        {
            return current;
        }

        using var response = await Transmit(
            new HttpRequestMessage(HttpMethod.Post, Relative("api/sessions/renewal"))
            {
                Content = JsonContent.Create(new SessionKeyRequest(refused.SessionKey)),
            },
            cancellationToken);

        if (response.StatusCode == HttpStatusCode.Unauthorized)
        {
            sessions.Forget(Address);
        }

        return response.IsSuccessStatusCode
            ? Keep((await response.Content.ReadFromJsonAsync<SessionResponse>(cancellationToken))!)
            : throw await Failure(response, cancellationToken);
    }

    private Session Keep(SessionResponse response)
    {
        var session = new Session(response.AccessToken, response.SessionKey, response.Account.Email);
        sessions.Save(Address, session);
        return session;
    }

    // The content is not disposed with the request, so that the same content can be sent again after a renewal.
    private static HttpRequestMessage Authorized(HttpMethod method, string path, HttpContent? content, Session session) =>
        new(method, Relative(path))
        {
            Content = content,
            Headers = { Authorization = new AuthenticationHeaderValue("Bearer", session.AccessToken) },
        };

    private static Uri Relative(string path) => new(path, UriKind.Relative);

    private async Task<HttpResponseMessage> Transmit(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        try
        {
            return await http.SendAsync(request, cancellationToken);
        }
        catch (HttpRequestException exception)
        {
            throw new CliException($"Arboria cannot be reached at {Address}: {exception.Message}", exception);
        }
    }

    private async Task<CliException> Failure(HttpResponseMessage response, CancellationToken cancellationToken) =>
        response.StatusCode == HttpStatusCode.Unauthorized
            ? new CliException($"Your session on {Address} has ended: run `genealogie login <email>` again.")
            : await Problem(response, cancellationToken);

    private static async Task<CliException> Problem(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        var problem = await ReadProblem(response, cancellationToken);
        var message = problem?.Title ?? $"Arboria answered {(int)response.StatusCode} {response.ReasonPhrase}.";
        return new CliException(problem?.Line is { } line ? $"Line {line}: {message}" : message);
    }

    private static async Task<ProblemResponse?> ReadProblem(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        try
        {
            return await response.Content.ReadFromJsonAsync<ProblemResponse>(cancellationToken);
        }
        catch (Exception exception) when (exception is System.Text.Json.JsonException or NotSupportedException)
        {
            return null;
        }
    }
}
