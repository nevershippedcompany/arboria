using FluentAssertions;
using Microsoft.Extensions.Options;
using Genealogie.Domain.Accounts;
using Genealogie.Infrastructure.PersonalData;
using Genealogie.Infrastructure.Tests.Shared;

namespace Genealogie.Infrastructure.Tests.PersonalData;

public sealed class AesGcmPersonalDataProtectorTests : IDisposable
{
    private static readonly AccountId Ada = new(Guid.NewGuid());
    private static readonly AccountId Grace = new(Guid.NewGuid());

    private readonly TemporaryDirectory directory = new();
    private readonly string masterKey = Fixtures.NewKey();

    public void Dispose() => directory.Dispose();

    [Fact]
    public void A_protected_payload_reads_back_for_its_subject()
    {
        var protector = NewProtector();

        protector.Unprotect(Ada, protector.Protect(Ada, "ada@example.com")).Should().Be("ada@example.com");
    }

    [Fact]
    public void A_payload_cannot_be_read_as_someone_else_s()
    {
        var protector = NewProtector();
        protector.Protect(Grace, "grace@example.com");

        protector.Invoking(it => it.Unprotect(Grace, protector.Protect(Ada, "ada@example.com")))
            .Should().Throw<System.Security.Cryptography.CryptographicException>();
    }

    [Fact]
    public void Data_keys_are_useless_without_the_master_key()
    {
        var protectedPayload = NewProtector().Protect(Ada, "ada@example.com");
        var withAnotherMasterKey = NewProtector(Fixtures.NewKey());

        withAnotherMasterKey.Invoking(it => it.Unprotect(Ada, protectedPayload))
            .Should().Throw<System.Security.Cryptography.CryptographicException>();
    }

    private AesGcmPersonalDataProtector NewProtector(string? key = null) =>
        new(new FileDataKeyStore(Options.Create(new PersonalDataEncryptionOptions
        {
            MasterKey = key ?? masterKey,
            KeyDirectory = directory.Path,
        })));
}
