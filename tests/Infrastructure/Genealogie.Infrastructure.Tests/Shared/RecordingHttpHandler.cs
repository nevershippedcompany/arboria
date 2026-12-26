using System.Net;
using System.Text;

namespace Genealogie.Infrastructure.Tests.Shared;

/// <summary>Answers every request with the given status and keeps what was sent, so no test reaches the network.</summary>
public sealed class RecordingHttpHandler(HttpStatusCode status = HttpStatusCode.OK, string? answer = null) : HttpMessageHandler
{
    public HttpRequestMessage? Request { get; private set; }

    public string? Body { get; private set; }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Request = request;
        Body = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
        var response = new HttpResponseMessage(status);
        if (answer is not null)
        {
            response.Content = new StringContent(answer, Encoding.UTF8, "application/json");
        }
        return response;
    }
}
