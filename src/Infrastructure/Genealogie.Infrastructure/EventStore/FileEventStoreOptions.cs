using System.ComponentModel.DataAnnotations;

namespace Genealogie.Infrastructure.EventStore;

public sealed class FileEventStoreOptions
{
    public const string Section = "EventStore";

    /// <summary>The JSON Lines file holding the event log, one event per line.</summary>
    [Required]
    public string FilePath { get; set; } = string.Empty;
}
