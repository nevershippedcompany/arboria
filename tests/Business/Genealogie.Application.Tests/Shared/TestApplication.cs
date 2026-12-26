using Genealogie.Application.Accounts;
using Genealogie.Application.Accounts.CompleteLogin;
using Genealogie.Application.Accounts.CompleteRegistration;
using Genealogie.Application.Accounts.GetAccount;
using Genealogie.Application.Accounts.RequestLogin;
using Genealogie.Application.Accounts.RequestRegistration;
using Genealogie.Application.EventSourcing;
using Genealogie.Application.Verifications;
using Genealogie.Domain.Accounts;
using Genealogie.Domain.Verifications;

namespace Genealogie.Application.Tests.Shared;

/// <summary>The use cases wired to in-memory fakes, plus shortcuts to reach a given state.</summary>
public sealed class TestApplication
{
    public static readonly EmailAddress AdaEmail = EmailAddress.Create("ada@example.com").ShouldSucceed();
    public static readonly AccountName AdaName = AccountName.Create("Ada").ShouldSucceed();
    public static readonly OneTimeCode WrongCode = OneTimeCode.Create("000000").ShouldSucceed();

    public TestApplication()
    {
        var identifiers = new SequentialIdentifierGenerator();
        var codes = new FixedOneTimeCodeGenerator();
        var registrations = new OneTimeCodeVerification<PendingRegistration>(
            new InMemoryPendingVerificationStore<PendingRegistration>(), codes, Sender, identifiers, Clock);
        var logins = new OneTimeCodeVerification<PendingLogin>(
            new InMemoryPendingVerificationStore<PendingLogin>(), codes, Sender, identifiers, Clock);

        RequestRegistration = new RequestRegistration(EventStore, Fingerprinter, registrations);
        CompleteRegistration = new CompleteRegistration(registrations, EventStore, Fingerprinter, identifiers, Clock);
        RequestLogin = new RequestLogin(EventStore, Fingerprinter, logins);
        CompleteLogin = new CompleteLogin(logins, EventStore);
        GetAccount = new GetAccount(EventStore);
    }

    public InMemoryEventStore EventStore { get; } = new();

    public FakeClock Clock { get; } = new();

    public RecordingOneTimeCodeSender Sender { get; } = new();

    public IEmailAddressFingerprinter Fingerprinter { get; } = new ReversingEmailAddressFingerprinter();

    public RequestRegistration RequestRegistration { get; }

    public CompleteRegistration CompleteRegistration { get; }

    public RequestLogin RequestLogin { get; }

    public CompleteLogin CompleteLogin { get; }

    public GetAccount GetAccount { get; }

    public static OneTimeCode SentCode => FixedOneTimeCodeGenerator.Code;

    public async Task<VerificationId> RequestAdaRegistration() =>
        (await RequestRegistration.Execute(new RequestRegistrationCommand(AdaEmail, AdaName), CancellationToken.None)).ShouldSucceed();

    public async Task<Account> RegisterAda() =>
        (await CompleteRegistration.Execute(new CompleteRegistrationCommand(await RequestAdaRegistration(), SentCode), CancellationToken.None)).ShouldSucceed();

    public void SeedRegistration(AccountId id, EmailAddress email) =>
        EventStore.Seed(new TaggedEvent(
            new AccountRegistered(id, email, AdaName, Clock.Now),
            [AccountTags.Account(id), AccountTags.EmailAddress(Fingerprinter.Fingerprint(email))]));
}
