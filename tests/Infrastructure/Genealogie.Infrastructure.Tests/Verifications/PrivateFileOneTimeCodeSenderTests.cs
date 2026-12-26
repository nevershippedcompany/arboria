using System.Runtime.Versioning;
using FluentAssertions;
using Genealogie.Domain.Verifications;
using Genealogie.Infrastructure.Tests.Shared;
using Genealogie.Infrastructure.Verifications;
using Microsoft.Extensions.Options;

namespace Genealogie.Infrastructure.Tests.Verifications;

public sealed class PrivateFileOneTimeCodeSenderTests : IDisposable
{
    private static readonly VerificationId Reference = new(Guid.Parse("0f8fad5b-d9cb-469f-a165-70867728950e"));
    private readonly TemporaryDirectory directory = new();

    [Fact]
    public async Task The_code_is_written_to_a_file_named_after_the_verification_reference()
    {
        await Send("123456");

        (await File.ReadAllTextAsync(CodeFile)).Should().Be("123456\n");
    }

    [Fact]
    [UnsupportedOSPlatform("windows")]
    public async Task Only_the_owner_of_the_process_can_read_the_code()
    {
        await Send("123456");

        File.GetUnixFileMode(CodeFile).Should().Be(UnixFileMode.UserRead | UnixFileMode.UserWrite);
    }

    [Fact]
    public async Task The_recipient_address_is_written_nowhere()
    {
        await Send("123456");

        Directory.EnumerateFiles(directory.Path).Should().ContainSingle()
            .Which.Should().NotContain("ada", "the file name is the verification reference");
        (await File.ReadAllTextAsync(CodeFile)).Should().NotContain("ada@example.com");
    }

    private string CodeFile => directory.File($"{Reference}.code");

    private async Task Send(string code)
    {
        using var sender = new PrivateFileOneTimeCodeSender(
            Options.Create(new PrivateFileOneTimeCodeOptions { Directory = directory.Path }));
        await sender.Send(Fixtures.Email("ada@example.com"), Reference, Code(code), CancellationToken.None);
    }

    private static OneTimeCode Code(string value) =>
        OneTimeCode.Create(value).Match(code => code, error => throw new InvalidOperationException(error.Message));

    public void Dispose() => directory.Dispose();
}
