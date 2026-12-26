using Genealogie.Domain.Results;

namespace Genealogie.Api.OAuth;

public static class OAuthErrors
{
    public static readonly Error InvalidRedirectUri =
        new("oauth.invalid_redirect_uri", "Arboria only sends an authorization back to Claude or ChatGPT.");

    public static readonly Error InvalidRequest =
        new("oauth.invalid_request", "The authorization request is incomplete: a client, a redirect address and an S256 code challenge are required.");

    // Why a code or a refresh token is refused is not told apart, like a refused session key.
    public static readonly Error InvalidGrant =
        new("oauth.invalid_grant", "The authorization code or the refresh token is invalid, expired or already used.");

    public static readonly Error UnsupportedGrantType =
        new("oauth.unsupported_grant_type", "Only the authorization_code and refresh_token grants are supported.");
}
