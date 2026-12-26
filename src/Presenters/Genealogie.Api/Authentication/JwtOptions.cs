using System.ComponentModel.DataAnnotations;

namespace Genealogie.Api.Authentication;

public sealed class JwtOptions
{
    public const string Section = "Jwt";

    [Required]
    public string Issuer { get; set; } = string.Empty;

    [Required]
    public string Audience { get; set; } = string.Empty;

    /// <summary>Base64 secret of at least 32 bytes, signing the tokens with HMAC-SHA256.</summary>
    [Required]
    public string SigningKey { get; set; } = string.Empty;

    /// <summary>
    /// Short, since an access token cannot be revoked: a closed session stays reachable with it until it expires.
    /// </summary>
    public TimeSpan Lifetime { get; set; } = TimeSpan.FromMinutes(15);
}
