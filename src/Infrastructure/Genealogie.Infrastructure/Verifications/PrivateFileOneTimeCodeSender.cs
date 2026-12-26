using System.Text;
using Genealogie.Application.Verifications;
using Genealogie.Domain.Accounts;
using Genealogie.Domain.Verifications;
using Microsoft.Extensions.Options;

namespace Genealogie.Infrastructure.Verifications;

public sealed class PrivateFileOneTimeCodeOptions
{
    public const string Section = "OneTimeCodes:File";

    /// <summary>In production, the operator-only tmpfs mounted by the Compose file.</summary>
    public string Directory { get; set; } = "/run/genealogy-codes";
}

/// <summary>
/// Leaves each code in a file only the API's own user can read, named after the verification reference, so the
/// operator reads it from a private console session and the code never reaches the logs.
/// </summary>
public sealed class PrivateFileOneTimeCodeSender(IOptions<PrivateFileOneTimeCodeOptions> options) : IOneTimeCodeSender, IDisposable
{
    private readonly Timer cleanup = new(_ => Purge(options.Value.Directory), null, TimeSpan.FromSeconds(30), TimeSpan.FromSeconds(30));

    public async Task Send(EmailAddress recipient, VerificationId verificationId, OneTimeCode code, CancellationToken cancellationToken)
    {
        if (OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException("The private code file needs Unix file permissions.");
        }

        var path = Path.Combine(options.Value.Directory, $"{verificationId}.code");
        var staging = path + ".tmp";
        try
        {
            await using (var stream = new FileStream(staging, new FileStreamOptions
            {
                Mode = FileMode.CreateNew,
                Access = FileAccess.Write,
                UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite,
            }))
            {
                await stream.WriteAsync(Encoding.ASCII.GetBytes(code.Value + "\n"), cancellationToken);
            }
            File.Move(staging, path);
        }
        finally
        {
            File.Delete(staging);
        }
    }

    private static void Purge(string directory)
    {
        if (!Directory.Exists(directory))
        {
            return;
        }

        var now = DateTime.UtcNow;
        foreach (var path in Directory.EnumerateFiles(directory))
        {
            if (now - File.GetLastWriteTimeUtc(path) >= OneTimeCodeChallenge.Lifetime)
            {
                File.Delete(path);
            }
        }
    }

    public void Dispose() => cleanup.Dispose();
}
