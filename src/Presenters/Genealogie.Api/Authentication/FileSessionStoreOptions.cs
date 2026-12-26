using System.ComponentModel.DataAnnotations;

namespace Genealogie.Api.Authentication;

public sealed class FileSessionStoreOptions
{
    public const string Section = "Sessions";

    /// <summary>The JSON file holding the open sessions.</summary>
    [Required]
    public string FilePath { get; set; } = string.Empty;
}
