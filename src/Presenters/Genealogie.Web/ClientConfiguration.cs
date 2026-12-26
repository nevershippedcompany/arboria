using System.ComponentModel.DataAnnotations;

namespace Genealogie.Web;

/// <summary>The settings the Angular client reads at startup from <c>/config.json</c>.</summary>
public sealed class ClientConfiguration
{
    public const string Section = "Client";

    /// <summary>The base address of Genealogie.Api, without a trailing slash.</summary>
    [Required]
    public string ApiUrl { get; set; } = string.Empty;

    /// <summary>
    /// Where the source code of the running version is published. The AGPL (section 13) requires offering it to
    /// everyone who uses the application over a network: a modified version must name its own repository.
    /// </summary>
    [Required]
    public string SourceUrl { get; set; } = string.Empty;

    /// <summary>Points <see cref="SourceUrl"/> at the commit that was built, when it is known.</summary>
    public void PinSourceTo(string? commit)
    {
        if (commit is { Length: 40 })
        {
            SourceUrl = $"{SourceUrl.TrimEnd('/')}/tree/{commit}";
        }
    }
}
