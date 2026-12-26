using System.ComponentModel.DataAnnotations;

namespace Genealogie.Infrastructure.PersonalData;

public sealed class PersonalDataEncryptionOptions
{
    public const string Section = "PersonalData:Encryption";

    /// <summary>Base64 256-bit key wrapping every person's data key. It comes from a secret store.</summary>
    [Required]
    public string MasterKey { get; set; } = string.Empty;

    /// <summary>Where the wrapped data keys are kept — never next to the events.</summary>
    [Required]
    public string KeyDirectory { get; set; } = string.Empty;
}
