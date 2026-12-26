using System.ComponentModel.DataAnnotations;
using Genealogie.Domain.Sharing;

namespace Genealogie.Api.OAuth;

public sealed class OAuthOptions
{
    public const string Section = "OAuth";

    /// <summary>
    /// Where people reach Genealogie, such as <c>https://genealogie.example.com</c>: the web client serves the authorization
    /// page there and relays the API, the MCP endpoint and the discovery documents.
    /// </summary>
    [Required]
    public string PublicUrl { get; set; } = string.Empty;

    public string Issuer => PublicUrl.TrimEnd('/');

    public string AuthorizationEndpoint => $"{Issuer}/authorize";

    /// <summary>The page of the web client where the holder of a ticket sends the document.</summary>
    public string UploadPage(Guid ticket) => $"{Issuer}/upload/{ticket}";

    /// <summary>The address given away with a share link. A browser never sends what follows the # to a server.</summary>
    public string SharedTreePage(ShareLinkKey key) => $"{Issuer}/shared-tree#{key.Value}";

    /// <summary>The page an invited relative is sent to, with or without an account.</summary>
    public string InvitationPage => $"{Issuer}/invitation";

    public string TokenEndpoint => $"{Issuer}/api/oauth/token";

    public string RegistrationEndpoint => $"{Issuer}/api/oauth/clients";

    /// <summary>The MCP server, as people enter its address in their assistant.</summary>
    public string McpResource => $"{Issuer}/mcp";

    public string McpResourceMetadata => $"{Issuer}/.well-known/oauth-protected-resource/mcp";
}
