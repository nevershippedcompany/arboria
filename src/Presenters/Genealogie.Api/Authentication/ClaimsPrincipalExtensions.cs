using System.Security.Claims;
using Microsoft.IdentityModel.JsonWebTokens;
using Genealogie.Domain.Accounts;

namespace Genealogie.Api.Authentication;

public static class ClaimsPrincipalExtensions
{
    /// <summary>The account of the signed-in holder, as written in the access token by <see cref="AccessTokenIssuer"/>.</summary>
    public static AccountId AccountId(this ClaimsPrincipal user) =>
        new(Guid.Parse(user.FindFirstValue(JwtRegisteredClaimNames.Sub)!));
}
