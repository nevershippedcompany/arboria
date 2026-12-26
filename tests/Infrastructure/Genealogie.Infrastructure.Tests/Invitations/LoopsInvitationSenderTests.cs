using System.Net;
using System.Text.Json;
using FluentAssertions;
using Genealogie.Infrastructure.Invitations;
using Genealogie.Infrastructure.Loops;
using Genealogie.Infrastructure.Tests.Shared;
using Microsoft.Extensions.Options;

namespace Genealogie.Infrastructure.Tests.Invitations;

public sealed class LoopsInvitationSenderTests
{
    [Fact]
    public async Task The_invitation_names_the_inviter_and_leads_to_its_page()
    {
        var handler = new RecordingHttpHandler();

        await Send(handler);

        handler.Request!.Headers.Authorization!.ToString().Should().Be("Bearer test-api-key");
        using var body = JsonDocument.Parse(handler.Body!);
        body.RootElement.GetProperty("transactionalId").GetString().Should().Be("invitation-email");
        body.RootElement.GetProperty("email").GetString().Should().Be("grace@example.com");
        var variables = body.RootElement.GetProperty("dataVariables");
        variables.GetProperty("inviterName").GetString().Should().Be("Ada");
        variables.GetProperty("invitationUrl").GetString().Should().Be("https://genealogie.example.com/invitation");
    }

    [Fact]
    public async Task A_refused_email_is_a_technical_failure()
    {
        var sending = () => Send(new RecordingHttpHandler(HttpStatusCode.BadRequest));

        await sending.Should().ThrowAsync<HttpRequestException>();
    }

    [Fact]
    public void Nothing_can_be_sent_until_the_email_is_configured()
    {
        Sender(new RecordingHttpHandler(), "").IsAvailable.Should().BeFalse();
        Sender(new RecordingHttpHandler()).IsAvailable.Should().BeTrue();
    }

    private static LoopsInvitationSender Sender(RecordingHttpHandler handler, string email = "invitation-email") =>
        new(new HttpClient(handler), Options.Create(new LoopsOptions { ApiKey = "test-api-key", InvitationTransactionalId = email }));

    private static Task Send(RecordingHttpHandler handler) => Sender(handler).Send(
        Fixtures.Email("grace@example.com"), Fixtures.Registration().Name, new Uri("https://genealogie.example.com/invitation"), CancellationToken.None);
}
