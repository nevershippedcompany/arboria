using Genealogie.Application.Accounts;
using Genealogie.Application.Common;
using Genealogie.Application.Invitations;
using Genealogie.Application.Verifications;
using Genealogie.Domain.Accounts;
using Genealogie.Domain.Results;
using Genealogie.Domain.Verifications;

namespace Genealogie.Application.Tests.Shared;

public sealed class FakeClock : IClock
{
    public DateTimeOffset Now { get; set; } = new(2026, 9, 26, 10, 0, 0, TimeSpan.Zero);
}

public sealed class SequentialIdentifierGenerator : IIdentifierGenerator
{
    private int next;

    public Guid NewIdentifier() => new($"00000000-0000-0000-0000-{++next:D12}");
}

public sealed class FixedOneTimeCodeGenerator : IOneTimeCodeGenerator
{
    public static readonly OneTimeCode Code = OneTimeCode.Create("123456").ShouldSucceed();

    public OneTimeCode Generate() => Code;
}

public sealed class RecordingOneTimeCodeSender : IOneTimeCodeSender
{
    public List<(EmailAddress Recipient, OneTimeCode Code)> Sent { get; } = [];

    public Task Send(EmailAddress recipient, VerificationId verificationId, OneTimeCode code, CancellationToken cancellationToken)
    {
        Sent.Add((recipient, code));
        return Task.CompletedTask;
    }
}

public sealed class InMemoryPendingVerificationStore<TPending> : IPendingVerificationStore<TPending>
    where TPending : IPendingVerification
{
    private readonly Dictionary<VerificationId, TPending> pending = [];

    public Task Save(TPending verification, CancellationToken cancellationToken)
    {
        pending[verification.Id] = verification;
        return Task.CompletedTask;
    }

    public Task<Maybe<TPending>> Find(VerificationId id, CancellationToken cancellationToken) =>
        Task.FromResult(pending.TryGetValue(id, out var verification) ? Maybe<TPending>.Some(verification) : Maybe<TPending>.None);

    public Task Remove(VerificationId id, CancellationToken cancellationToken)
    {
        pending.Remove(id);
        return Task.CompletedTask;
    }
}

public sealed class ReversingEmailAddressFingerprinter : IEmailAddressFingerprinter
{
    public string Fingerprint(EmailAddress email) => new([.. email.Value.Reverse()]);
}

public sealed class RecordingInvitationSender : IInvitationSender
{
    public bool IsAvailable { get; set; } = true;

    public List<(EmailAddress Recipient, AccountName InviterName, Uri Page)> Sent { get; } = [];

    public Task Send(EmailAddress recipient, AccountName inviterName, Uri invitationPage, CancellationToken cancellationToken)
    {
        Sent.Add((recipient, inviterName, invitationPage));
        return Task.CompletedTask;
    }
}
