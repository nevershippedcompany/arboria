using System.Buffers.Text;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.WebUtilities;
using Genealogie.Api.OAuth;

namespace Genealogie.Api.Tests.Shared;

/// <summary>Plays Claude in the OAuth flow: it proves with PKCE that it is the one that asked for the code.</summary>
public sealed class OAuthClient
{
    public const string ClientId = "claude";

    public string CodeVerifier { get; } = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));

    public string CodeChallenge => Base64Url.EncodeToString(SHA256.HashData(Encoding.ASCII.GetBytes(CodeVerifier)));

    public AuthorizationRequest Request(string redirectUri = RedirectUris.Claude) =>
        new(ClientId, redirectUri, CodeChallenge, "S256", State: "state-1");

    /// <summary>Has the holder signed in to <paramref name="holder"/> authorize the client, and reads the code it gets back.</summary>
    public async Task<string> Authorize(HttpClient holder)
    {
        var response = await holder.PostAsJsonAsync("/api/oauth/authorizations", Request());
        var redirect = (await response.Content.ReadFromJsonAsync<AuthorizationResponse>())!;
        return QueryHelpers.ParseQuery(new Uri(redirect.RedirectUrl).Query)["code"]!;
    }

    public FormUrlEncodedContent Exchange(string code, string? codeVerifier = null) =>
        new(new Dictionary<string, string>
        {
            ["grant_type"] = "authorization_code",
            ["code"] = code,
            ["redirect_uri"] = RedirectUris.Claude,
            ["client_id"] = ClientId,
            ["code_verifier"] = codeVerifier ?? CodeVerifier,
        });

    public static FormUrlEncodedContent Refresh(string refreshToken) =>
        new(new Dictionary<string, string> { ["grant_type"] = "refresh_token", ["refresh_token"] = refreshToken, ["client_id"] = ClientId });

    /// <summary>Goes through the whole flow for the holder signed in to <paramref name="holder"/>.</summary>
    public async Task<TokenResponse> Tokens(HttpClient holder)
    {
        var response = await holder.PostAsync("/api/oauth/token", Exchange(await Authorize(holder)));
        return (await response.Content.ReadFromJsonAsync<TokenResponse>())!;
    }
}
