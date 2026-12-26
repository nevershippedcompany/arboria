using System.ComponentModel.DataAnnotations;

namespace Genealogie.Infrastructure.Loops;

public sealed class LoopsOptions
{
    public const string Section = "Loops";

    /// <summary>Loops API key. It comes from a secret store.</summary>
    [Required]
    public string ApiKey { get; set; } = string.Empty;

    /// <summary>The published Loops transactional email that carries the code in its <c>code</c> data variable.</summary>
    [Required]
    public string OneTimeCodeTransactionalId { get; set; } = string.Empty;

    /// <summary>
    /// The published Loops transactional email that carries an invitation, with its <c>inviterName</c> and
    /// <c>invitationUrl</c> data variables. Without it, invitations are not emailed.
    /// </summary>
    public string InvitationTransactionalId { get; set; } = string.Empty;
}
