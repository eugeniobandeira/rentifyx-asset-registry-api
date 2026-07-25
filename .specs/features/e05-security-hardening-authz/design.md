# Design: M5 Security Hardening — Role-Based Authorization

## Decisions

### D-1: Test auth via `TestAuthHandler` (spec's option b), not a self-signed RSA keypair

Confirmed against `InfrastructureDependencyInjection.AddJwtAuthentication` (line 109): auth scheme
is `JwtBearerDefaults.AuthenticationScheme`, options built from `TokenValidationParameters` with
`ValidateLifetime=true`, `ClockSkew=Zero`, RSA public key imported from PEM. Overriding this in
`CustomWebApplicationFactory` to also verify a test-signed token would require generating and
wiring a throwaway RSA keypair through the test host's `IssuerSigningKey`, plus constructing valid
`iat`/`exp`/`iss`/`aud` claims by hand.

Simpler and sufficient: replace the whole authentication scheme in the test host with a
`TestAuthHandler : AuthenticationHandler<AuthenticationSchemeOptions>` that builds an
`AuthenticationTicket` directly from headers the test sets — no token, no signing, no RSA.
`CustomWebApplicationFactory.ConfigureWebHost` swaps the real `AddJwtBearer` scheme for
`AddAuthentication(TestAuthHandler.SchemeName).AddScheme<AuthenticationSchemeOptions, TestAuthHandler>(...)`
via `services.RemoveAll` + re-register, matching the file's existing pattern for
`IAssetRepository`/`IMediaStorageService` fakes.

`TestAuthHandler` reads two custom headers set by the test client:
- `X-Test-Sub` (Guid string) → becomes the `sub` claim
- `X-Test-Role` (string, e.g. `Owner`/`Admin`) → becomes the `role` claim (bare type, matching
  identity-api's real shape, not `ClaimTypes.Role`)

If neither header is present, `HandleAuthenticateAsync` returns `AuthenticateResult.NoResult()` —
the request is unauthenticated, exercising the real 401 path for "no token" test cases without a
separate code path.

A test helper extension (`HttpClientAuthExtensions.WithTestAuth(this HttpClient, Guid sub, string
role)` or similar, `03-tests/05-Integration/Extensions/`) sets both headers on a client instance so
existing tests read naturally (`client.WithTestAuth(ownerId, "Owner").PostAsJsonAsync(...)`).

### D-2: Claim extraction — new `Api/Extensions/ClaimsPrincipalExtensions.cs`

One new extension method, used by all 7 write endpoints and `GetAssetById`:

```csharp
internal static class ClaimsPrincipalExtensions
{
    internal static bool TryGetCallerId(this ClaimsPrincipal user, out Guid callerId)
    {
        string? sub = user.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;
        return Guid.TryParse(sub, out callerId);
    }
}
```

Per spec's Validation Rules, a missing/malformed `sub` fails closed. Since `.RequireAuthorization()`
already guarantees a valid authenticated principal reached the endpoint delegate, `TryGetCallerId`
failing here means identity-api issued a token without a parseable `sub` — endpoint returns
`Results.Problem(statusCode: 401)` directly (not routed through `ErrorOr`, since this is a
token-shape defect, not an application-layer error).

Admin endpoints don't need a `TryGetIsAdmin`-style helper — the `AdminOnly` policy having passed is
already the proof; endpoints pass a literal `true` for `IsAdmin`/`IsCallerAdmin`, exactly as the
spec's Handler/Service Logic section states.

### D-3: `AddJwtAuthentication` gains `RoleClaimType` + `AdminOnly` policy

`InfrastructureDependencyInjection.cs` line ~118-124, add to `TokenValidationParameters`:

```csharp
RoleClaimType = "role",
```

And after `services.AddAuthorization();` (line 136), replace with:

```csharp
services.AddAuthorizationBuilder()
    .AddPolicy("AdminOnly", policy => policy.RequireRole("Admin"));
```

(`RequireRole` now resolves correctly against the `role` claim once `RoleClaimType` is set —
without it, `RequireRole`/`IsInRole` silently always return `false`, per spec's flagged risk.)

### D-4: Per-endpoint changes — mechanical, same shape across all 7 write endpoints

Every affected endpoint's `.MapPost`/`.MapGet`/`.MapPatch` chain:
- Removes `.AllowAnonymous()`
- Adds `.RequireAuthorization()` (or `.RequireAuthorization("AdminOnly")` for the 3 admin-only ones)

Every affected endpoint's `HandleAsync` gains, as its first statement:

```csharp
if (!httpContext.User.TryGetCallerId(out Guid ownerId))
    return Results.Problem(statusCode: StatusCodes.Status401Unauthorized);
```

(admin-only endpoints skip this — they only need `IsAdmin = true`, no `ownerId` extraction, per D-2)

then construct the real `Request`/local `Body`-merge using `ownerId` instead of a body-supplied
field, per spec's Request/Input section (each `Body` record loses its `OwnerId`/`IsAdmin`
parameter, matching the removed field exactly — see spec's Request/Input for the concrete
before/after per endpoint).

### D-5: `GetAssetById` — Application-layer change

`GetAssetByIdRequest` becomes:

```csharp
public sealed record GetAssetByIdRequest(Guid AssetId, Guid CallerId, bool IsCallerAdmin);
```

`GetAssetByIdHandler.HandleAsync`, after the existing not-found check (line 21-25), before
`AssetMapper.ToGetByIdResponse`:

```csharp
if (asset.Status != AssetStatus.Active
    && asset.OwnerId != request.CallerId
    && !request.IsCallerAdmin)
{
    return Error.Forbidden(AssetErrorCodes.NotOwner, "Not authorized to view this asset.");
}
```

`GetAssetById.cs` endpoint: drop `.AllowAnonymous()` → `.RequireAuthorization()`; `HandleAsync`
extracts `CallerId` via D-2's helper and `IsCallerAdmin` via
`httpContext.User.IsInRole("Admin")` (works now that `RoleClaimType` is set, D-3), then constructs
`new GetAssetByIdRequest(id, callerId, isCallerAdmin)`.

## Files touched

**Api layer (endpoint files, mechanical per D-4):**
`CreateAsset.cs`, `GetAssetById.cs` (also D-5), `RequestMediaUpload.cs`, `ConfirmMediaUpload.cs`,
`SubmitForModeration.cs`, `AdminReviewAsset.cs`, `CreateCategory.cs`, `UpdateCategory.cs`
(`SearchAssets.cs`/`ListCategories.cs` — untouched, stay public per spec)

**New:**
`Api/Extensions/ClaimsPrincipalExtensions.cs` (D-2)
`Tests.Integration/Auth/TestAuthHandler.cs` (D-1)
`Tests.Integration/Extensions/HttpClientAuthExtensions.cs` (D-1)

**Modified:**
`IoC/InfrastructureDependencyInjection.cs` (D-3)
`Application/Features/Assets/Handlers/GetById/Request/GetAssetByIdRequest.cs` (D-5)
`Application/Features/Assets/Handlers/GetById/GetAssetByIdHandler.cs` (D-5)
`Tests.Integration/CustomWebApplicationFactory.cs` (D-1 — swap auth scheme alongside existing fake
repository wiring)
`Tests.Unit/.../GetAssetByIdHandlerTests.cs` (2 new cases per spec's Testing Strategy)
All existing integration tests in `AssetEndpointsTests.cs`/`CategoryEndpointsTests.cs` (attach
`WithTestAuth(...)` instead of a body-supplied `ownerId`/`isAdmin`)

## Verification

`dotnet build RentifyxAssetRegistry.slnx --configuration Release` clean, then
`dotnet test RentifyxAssetRegistry.slnx` — full suite (162 non-container + 29 Repositories,
per current STATE.md baseline) plus all new/updated auth-path integration tests green, 0
regressions.
