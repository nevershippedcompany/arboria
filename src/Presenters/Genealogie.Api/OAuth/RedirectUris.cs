namespace Genealogie.Api.OAuth;

/// <summary>
/// The addresses an authorization code may be sent to. Any client may register, but only Claude and ChatGPT receive
/// codes: a link crafted to send a code elsewhere is refused before the holder is asked anything.
/// </summary>
public static class RedirectUris
{
    /// <summary>Where claude.ai, Claude Desktop and the Claude mobile apps receive the code.</summary>
    public const string Claude = "https://claude.ai/api/mcp/auth_callback";

    /// <summary>
    /// Where ChatGPT receives the code. It uses this single address only with an authorization server that names itself
    /// in every answer (RFC 9207); otherwise it asks for an address of its own per connector.
    /// </summary>
    public const string ChatGpt = "https://chatgpt.com/connector_platform_oauth_redirect";

    /// <remarks>
    /// Claude Code, and the tools that test an MCP server, receive the code on the machine of the holder, on a port
    /// chosen for each login (RFC 8252): only a process of that machine can read it.
    /// </remarks>
    public static bool IsAllowed(string? candidate) =>
        candidate is Claude or ChatGpt
        || (Uri.TryCreate(candidate, UriKind.Absolute, out var uri)
            && uri.Scheme == Uri.UriSchemeHttp
            && uri.Host is "localhost" or "127.0.0.1"
            && string.IsNullOrEmpty(uri.UserInfo)
            && string.IsNullOrEmpty(uri.Fragment));
}
