using System.Security.Claims;
using Genealogie.Api.Authentication;
using Genealogie.Api.Common;
using Genealogie.Application.Accounts.GetAccount;
using Genealogie.Application.Common;
using Genealogie.Domain.Accounts;
using Genealogie.Domain.Results;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Options;
using ModelContextProtocol;
using ModelContextProtocol.Authentication;

namespace Genealogie.Api.OAuth;

/// <summary>
/// Makes Genealogie an OAuth authorization server, so that an assistant such as Claude or ChatGPT can act on behalf of an
/// account holder who agreed to it. The assistant registers itself, sends the holder to the authorization page of the
/// web client, and exchanges the code it gets back for tokens: an access token and a refresh token, which are the
/// access token and the key of a session. Both are for the MCP server only.
/// </summary>
public static class OAuthEndpoints
{
    private const string AuthorizationCode = "authorization_code";
    private const string RefreshToken = "refresh_token";
    private const string CodeChallengeMethod = "S256";
    private const string PublicClient = "none";

    private static readonly Dictionary<Error, string> OAuthErrorCodes = new()
    {
        [OAuthErrors.InvalidRedirectUri] = "invalid_redirect_uri",
        [OAuthErrors.InvalidRequest] = "invalid_request",
        [OAuthErrors.UnsupportedGrantType] = "unsupported_grant_type",
    };

    public static IEndpointRouteBuilder MapOAuthEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/.well-known/oauth-authorization-server", Metadata);
        // The MCP authentication handler serves this document only when the API is reached at its public address; behind
        // the relay of the web host, it is served here.
        endpoints.MapGet("/.well-known/oauth-protected-resource/mcp", (IOptions<OAuthOptions> options) =>
            Results.Json(McpResourceMetadata(options.Value), McpJsonUtilities.DefaultOptions));

        var oauth = endpoints.MapGroup("/api/oauth");
        oauth.MapPost("/clients", RegisterClient);
        oauth.MapPost("/authorizations", Authorize).RequireAuthorization();
        // Clients send the form of RFC 6749, not a page of the web client: there is no antiforgery token to check.
        oauth.MapPost("/token", IssueToken).DisableAntiforgery();

        return endpoints;
    }

    /// <summary>The protected resource metadata of the MCP server (RFC 9728), which names its authorization server.</summary>
    public static ProtectedResourceMetadata McpResourceMetadata(OAuthOptions options) =>
        new() { Resource = options.McpResource, AuthorizationServers = [options.Issuer], ResourceName = "Arboria" };

    private static AuthorizationServerMetadata Metadata(IOptions<OAuthOptions> options) =>
        new(
            options.Value.Issuer,
            options.Value.AuthorizationEndpoint,
            options.Value.TokenEndpoint,
            options.Value.RegistrationEndpoint,
            ResponseTypesSupported: ["code"],
            GrantTypesSupported: [AuthorizationCode, RefreshToken],
            CodeChallengeMethodsSupported: [CodeChallengeMethod],
            TokenEndpointAuthMethodsSupported: [PublicClient],
            AuthorizationResponseIssParameterSupported: true);

    // A registration is not kept: the redirect address of a code is checked against the allowed ones when the holder
    // authorizes, and the code is bound to the client identifier then.
    private static IResult RegisterClient(ClientRegistrationRequest request, IIdentifierGenerator identifiers, IClock clock)
    {
        var redirectUris = request.RedirectUris ?? [];
        return redirectUris.Length == 0 || !redirectUris.All(RedirectUris.IsAllowed)
            ? OAuthError(OAuthErrors.InvalidRedirectUri)
            : Results.Created(
                (string?)null,
                new ClientRegistrationResponse(
                    identifiers.NewIdentifier().ToString(),
                    clock.Now.ToUnixTimeSeconds(),
                    request.ClientName,
                    redirectUris,
                    GrantTypes: [AuthorizationCode, RefreshToken],
                    ResponseTypes: ["code"],
                    TokenEndpointAuthMethod: PublicClient));
    }

    private static IResult Authorize(AuthorizationRequest request, ClaimsPrincipal user, AuthorizationCodes codes, IOptions<OAuthOptions> options) =>
        Grant(request, user.AccountId()).Match(
            grant => Results.Ok(new AuthorizationResponse(RedirectUrl(grant, codes.Issue(grant), request.State, options.Value.Issuer))),
            ResultResponses.ToProblem);

    private static Result<AuthorizationGrant> Grant(AuthorizationRequest request, AccountId holder) =>
        !RedirectUris.IsAllowed(request.RedirectUri) ? OAuthErrors.InvalidRedirectUri
        : string.IsNullOrWhiteSpace(request.ClientId)
            || string.IsNullOrWhiteSpace(request.CodeChallenge)
            || request.CodeChallengeMethod != CodeChallengeMethod ? OAuthErrors.InvalidRequest
        : new AuthorizationGrant(holder, request.ClientId, request.RedirectUri!, request.CodeChallenge);

    // The issuer tells the client which authorization server answered (RFC 9207), so that a code from another one cannot
    // be slipped in its place.
    private static string RedirectUrl(AuthorizationGrant grant, string code, string? state, string issuer) =>
        QueryHelpers.AddQueryString(
            grant.RedirectUri,
            new Dictionary<string, string?> { ["code"] = code, ["state"] = state, ["iss"] = issuer }.Where(parameter => parameter.Value is not null));

    private static async Task<IResult> IssueToken(
        [FromForm(Name = "grant_type")] string? grantType,
        [FromForm(Name = "code")] string? code,
        [FromForm(Name = "redirect_uri")] string? redirectUri,
        [FromForm(Name = "client_id")] string? clientId,
        [FromForm(Name = "code_verifier")] string? codeVerifier,
        [FromForm(Name = "refresh_token")] string? refreshToken,
        AuthorizationCodes codes,
        Sessions sessions,
        GetAccount getAccount,
        AccessTokenIssuer tokens,
        IClock clock,
        IOptions<OAuthOptions> options,
        HttpResponse response,
        CancellationToken cancellationToken)
    {
        // The MCP server is the only resource a client is authorized for.
        var mcpServer = Maybe<string>.Some(options.Value.McpResource);
        var tokenGrant = grantType switch
        {
            AuthorizationCode => Exchange(codes.Redeem(code), clientId, redirectUri, codeVerifier, mcpServer, sessions, cancellationToken),
            RefreshToken => Renew(refreshToken, mcpServer, sessions, cancellationToken),
            _ => Task.FromResult<Result<(AccountId AccountId, SessionKey Key)>>(OAuthErrors.UnsupportedGrantType),
        };

        // Tokens must never be kept by a cache on their way (RFC 6749, section 5.1).
        response.Headers.CacheControl = "no-store";
        return (await tokenGrant
                .Bind(granted => getAccount.Execute(new GetAccountQuery(granted.AccountId), cancellationToken)
                    .Map(account => (Account: account, granted.Key))))
            .Match(
                granted =>
                {
                    var token = tokens.Issue(granted.Account, mcpServer);
                    var expiresIn = (long)Math.Round((token.ExpiresAt - clock.Now).TotalSeconds);
                    return Results.Ok(new TokenResponse(token.Token, "Bearer", expiresIn, granted.Key.Value));
                },
                OAuthError);
    }

    private static Task<Result<(AccountId AccountId, SessionKey Key)>> Exchange(
        Maybe<AuthorizationGrant> redeemed,
        string? clientId,
        string? redirectUri,
        string? codeVerifier,
        Maybe<string> resource,
        Sessions sessions,
        CancellationToken cancellationToken) =>
        redeemed.ToResult(OAuthErrors.InvalidGrant)
            .Bind(grant => grant.IsRedeemableBy(clientId, redirectUri, codeVerifier) ? Result.Ok(grant) : OAuthErrors.InvalidGrant)
            .Map(async grant => (grant.AccountId, await sessions.Open(grant.AccountId, resource, cancellationToken)));

    // The refresh token is the key of the session: renewing swaps it for the next one, which the client keeps. The key
    // of a session of the web client is refused, like the refresh token at the renewal of the web client.
    private static Task<Result<(AccountId AccountId, SessionKey Key)>> Renew(
        string? refreshToken,
        Maybe<string> resource,
        Sessions sessions,
        CancellationToken cancellationToken) =>
        SessionKey.Create(refreshToken)
            .Bind(key => sessions.Renew(key, resource, cancellationToken))
            .Map(renewed => (renewed.AccountId, renewed.Key));

    // Any other failure, such as an ended session or an account that no longer exists, means the grant is worth nothing.
    private static IResult OAuthError(Error error) =>
        Results.BadRequest(new OAuthErrorResponse(OAuthErrorCodes.GetValueOrDefault(error, "invalid_grant"), error.Message));
}
