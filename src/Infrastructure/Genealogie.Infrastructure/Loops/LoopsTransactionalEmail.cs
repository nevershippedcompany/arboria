using System.Net.Http.Headers;
using System.Net.Http.Json;
using Genealogie.Domain.Accounts;

namespace Genealogie.Infrastructure.Loops;

internal static class LoopsTransactionalEmail
{
    private static readonly Uri Endpoint = new("https://app.loops.so/api/v1/transactional");

    public static async Task SendLoopsEmail(this HttpClient http, string apiKey, string transactionalId, EmailAddress recipient,
        object dataVariables, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, Endpoint)
        {
            Headers = { Authorization = new AuthenticationHeaderValue("Bearer", apiKey) },
            Content = JsonContent.Create(new { transactionalId, email = recipient.Value, dataVariables }),
        };

        // The response body is not surfaced: it may echo the recipient's address.
        using var response = await http.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();
    }
}
