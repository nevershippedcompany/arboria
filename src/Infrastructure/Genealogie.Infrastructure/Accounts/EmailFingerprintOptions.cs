using System.ComponentModel.DataAnnotations;

namespace Genealogie.Infrastructure.Accounts;

public sealed class EmailFingerprintOptions
{
    public const string Section = "EmailFingerprint";

    /// <summary>
    /// Base64 secret of at least 32 bytes. It must never change once events are stored: every email tag is
    /// derived from it.
    /// </summary>
    [Required]
    public string Key { get; set; } = string.Empty;
}
