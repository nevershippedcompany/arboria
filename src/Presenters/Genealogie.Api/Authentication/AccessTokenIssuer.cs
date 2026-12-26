using System.Security.Claims;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Genealogie.Application.Common;
using Genealogie.Domain.Accounts;
using Genealogie.Domain.Results;

namespace Genealogie.Api.Authentication;

public sealed record AccessToken(string Token, DateTimeOffset ExpiresAt);

/// <summary>Issues the JWT a logged-in account holder presents on every request.</summary>
public sealed class AccessTokenIssuer(IOptions<JwtOptions> options, IClock clock)
{
    private readonly JsonWebTokenHandler handler = new();

    /// <summary>Issues a token for a resource, such as the MCP server, or for the API itself when there is none.</summary>
    public AccessToken Issue(Account account, Maybe<string> resource)
    {
        var jwt = options.Value;
        var now = clock.Now;
        var expiresAt = now + jwt.Lifetime;

        var token = handler.CreateToken(new SecurityTokenDescriptor
        {
            Issuer = jwt.Issuer,
            Audience = resource.Match(value => value, () => jwt.Audience),
            IssuedAt = now.UtcDateTime,
            NotBefore = now.UtcDateTime,
            Expires = expiresAt.UtcDateTime,
            Subject = new ClaimsIdentity(
            [
                new Claim(JwtRegisteredClaimNames.Sub, account.Id.ToString()),
                new Claim(JwtRegisteredClaimNames.Name, account.Name.Value),
                new Claim(JwtRegisteredClaimNames.Email, account.Email.Value),
            ]),
            SigningCredentials = new SigningCredentials(SigningKey(jwt), SecurityAlgorithms.HmacSha256),
        });

        return new AccessToken(token, expiresAt);
    }

    public static SymmetricSecurityKey SigningKey(JwtOptions jwt) => new(Convert.FromBase64String(jwt.SigningKey));
}
