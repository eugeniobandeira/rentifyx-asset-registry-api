using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace RentifyxAssetRegistry.Tests.Integration.Auth;

/// <summary>
/// Test-only authentication scheme replacing the real JWT bearer scheme in
/// <see cref="CustomWebApplicationFactory"/>. Builds a <see cref="ClaimsPrincipal"/> straight
/// from two headers instead of validating a real RS256 token - this repo only ever holds
/// identity-api's public key (ADR-AR-001), so mirroring real token signing in tests would need a
/// throwaway RSA keypair for no real verification benefit.
/// </summary>
public sealed class TestAuthHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    internal const string SchemeName = "TestScheme";
    internal const string SubHeader = "X-Test-Sub";
    internal const string RoleHeader = "X-Test-Role";

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Headers.TryGetValue(SubHeader, out var sub) || string.IsNullOrWhiteSpace(sub))
            return Task.FromResult(AuthenticateResult.NoResult());

        List<Claim> claims = [new Claim("sub", sub.ToString())];

        if (Request.Headers.TryGetValue(RoleHeader, out var role) && !string.IsNullOrWhiteSpace(role))
            claims.Add(new Claim("role", role.ToString()));

        // Explicit roleType="role" - matches AddJwtAuthentication's RoleClaimType so IsInRole/
        // RequireRole behave the same in tests as against a real token (ClaimsIdentity defaults
        // to ClaimTypes.Role otherwise, which this repo's real claims shape doesn't use either).
        ClaimsIdentity identity = new(claims, SchemeName, ClaimTypes.NameIdentifier, "role");
        ClaimsPrincipal principal = new(identity);
        AuthenticationTicket ticket = new(principal, SchemeName);

        return Task.FromResult(AuthenticateResult.Success(ticket));
    }
}
