using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;

namespace RentifyxAssetRegistry.Api.Extensions;

internal static class ClaimsPrincipalExtensions
{
    /// <summary>
    /// Extracts the caller's id from the JWT's "sub" claim. Returns false if the claim is missing
    /// or not a parseable Guid - identity-api should never issue such a token, but this repo
    /// doesn't control that code, so fail closed rather than pass Guid.Empty as an owner id.
    /// </summary>
    internal static bool TryGetCallerId(this ClaimsPrincipal user, out Guid callerId)
    {
        string? sub = user.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;
        return Guid.TryParse(sub, out callerId);
    }
}
