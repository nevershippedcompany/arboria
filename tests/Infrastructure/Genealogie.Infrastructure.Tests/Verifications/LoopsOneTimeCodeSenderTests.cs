using System.Net;
using System.Text.Json;
using FluentAssertions;
using Microsoft.Extensions.Options;
using Genealogie.Domain.Verifications;
using Genealogie.Infrastructure.Loops;
using Genealogie.Infrastructure.Tests.Shared;
using Genealogie.Infrastructure.Verifications;

namespace Genealogie.Infrastructure.Tests.Verifications;

public class LoopsOneTimeCodeSenderTests
{
    private static readonly LoopsOptions Settings = new() { ApiKey = "test-api-key", OneTimeCodeTransactionalId = "otp-email" };

    [Fact]
    public async Task The_code_is_sent_to_the_recipient_through_the_transactional_email()
    {
        var handler = new RecordingHttpHandler();

        await Send(handler);

        handler.Request!.Method.Should().Be(HttpMethod.Post);
        handler.Request.RequestUri.Should().Be(new Uri("https://app.loops.so/api/v1/transactional"));
        using var body = JsonDocument.Parse(handler.Body!);
        body.RootElement.GetProperty("transactionalId").GetString().Should().Be("otp-email");
        body.RootElement.GetProperty("email").GetString().Should().Be("ada@example.com");
        body.RootElement.GetProperty("dataVariables").GetProperty("code").GetString().Should().Be("123456");
    }

    [Fact]
    public async Task The_request_is_authenticated_with_the_api_key()
    {
        var handler = new RecordingHttpHandler();

        await Send(handler);

        handler.Request!.Headers.Authorization!.ToString().Should().Be("Bearer test-api-key");
    }

    [Fact]
    public async Task A_refused_email_is_a_technical_failure()
    {
        var sending = () => Send(new RecordingHttpHandler(HttpStatusCode.BadRequest));

        await sending.Should().ThrowAsync<HttpRequestException>();
    }

    private static Task Send(RecordingHttpHandler handler) =>
        new LoopsOneTimeCodeSender(new HttpClient(handler), Options.Create(Settings))
            .Send(
                Fixtures.Email("ada@example.com"),
                new VerificationId(Guid.NewGuid()),
                OneTimeCode.Create("123456").Match(code => code, error => throw new InvalidOperationException(error.Message)),
                CancellationToken.None);
}
