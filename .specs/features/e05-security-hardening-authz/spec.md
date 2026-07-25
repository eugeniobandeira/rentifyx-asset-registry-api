# Spec: M5 Security Hardening — Role-Based Authorization

## Summary

Closes the last open piece of ROADMAP's M5 "Security Hardening" feature: replaces the temporary,
caller-supplied `OwnerId`/`IsAdmin` request-body fields (present since E-03) with values derived
from the validated JWT's claims, and gates every endpoint behind real authentication —
`AllowAnonymous` (F-13's deliberate, temporary scope) is removed from every endpoint except the 3
genuinely-public read endpoints (`GetAssetById`, `SearchAssets`, `ListCategories`). Admin-only
endpoints (`CreateCategory`, `UpdateCategory`, `AdminReviewAsset`) additionally require the `role`
claim to equal `Admin`. JWT validation infrastructure (RS256, issuer/audience checks) already
exists (`InfrastructureDependencyInjection.AddJwtAuthentication`, ADR-AR-001) — this feature wires
real authorization on top of it, not new token validation.

## Domain / Module

Mostly Api layer — 9 of the 10 endpoints only change **where** the endpoint sources
`OwnerId`/`IsAdmin` from (JWT claims instead of the JSON body) and **which endpoints require auth**,
with no Application-layer changes. **One exception, confirmed by explicit user decision this
session:** `GetAssetById` becomes owner-or-admin-gated for non-`Active` assets (previously fully
public per F-13, deferred to this feature) — this DOES require a small `GetAssetByIdHandler`/
`GetAssetByIdRequest` change, see Handler/Service Logic below.

## Cross-Repo Contract — Verified, Not Assumed

`rentifyx-identity-api`'s `TokenService.cs` (`02-src/05-Infrastructure/.../Services/TokenService.cs`)
issues exactly 3 claims on its access token:

| Claim type | Value |
|---|---|
| `sub` (`JwtRegisteredClaimNames.Sub`) | the user's GUID id |
| `email` (`JwtRegisteredClaimNames.Email`) | the user's email |
| `"role"` — **bare custom string, not `ClaimTypes.Role`** | `user.Role.ToString()`, one of `Owner`/`Renter`/`Admin` |

Issuer/audience (`"rentifyx-identity"`/`"rentifyx-services"`) already match this repo's
`AddJwtAuthentication` config — confirmed identical in both repos' `appsettings.json`.

**Open risk, flagged not silently accepted:** this claims shape is **not a documented, versioned
contract** on identity-api's side — no ADR or `docs/contracts/` file enumerates it (identity-api's
ADR-006 only justifies custom-JWT-vs-Cognito at an architectural level, doesn't give exact claim
type strings). This spec is built against the current code as observed 2026-07-24. If identity-api
renames/removes a claim later without coordination, this repo's authorization breaks silently
(wrong/missing `OwnerId` derivation) rather than loudly. Recommend flagging to whoever owns
identity-api that this claims shape should get a contract doc — out of scope for this repo to fix
directly, but worth raising.

**Concrete integration detail this repo must handle:** because the role claim's type is the bare
string `"role"`, not `ClaimTypes.Role` (`.../identity/claims/role`), `ClaimsPrincipal.IsInRole(...)`
will **not** work unless `JwtBearerOptions.TokenValidationParameters.RoleClaimType` is explicitly
set to `"role"` — otherwise `IsInRole`/role-based `[Authorize(Roles=...)]`/policy checks silently
always return false. Must be set explicitly, not assumed to work by default.

## Interface Contract

| Endpoint | Auth today (F-13) | Auth after this feature |
|---|---|---|
| `POST /assets` | AllowAnonymous | Authenticated (any role) — `OwnerId` from `sub` claim |
| `GET /assets/{id}` | AllowAnonymous | Authenticated — see below, owner-or-admin gate on non-`Active` assets |
| `GET /assets` (search) | AllowAnonymous | **Unchanged** — stays public (always `Active`-only per F-08, no owner-only data exposed) |
| `POST /assets/{id}/media/upload-request` | AllowAnonymous | Authenticated — `OwnerId` from `sub` |
| `POST /assets/{id}/media/confirm` | AllowAnonymous | Authenticated — `OwnerId` from `sub` |
| `POST /assets/{id}/submit-for-moderation` | AllowAnonymous | Authenticated — `OwnerId` from `sub` |
| `POST /assets/{id}/admin-review` | AllowAnonymous | Authenticated + `role=Admin` — `IsAdmin` always `true` (policy already guarantees it) |
| `POST /categories` | AllowAnonymous | Authenticated + `role=Admin` |
| `PATCH /categories/{id}` | AllowAnonymous | Authenticated + `role=Admin` |
| `GET /categories` | AllowAnonymous | **Unchanged** — stays public |

## Request / Input — Body Schema Changes

**Breaking change to the 7 non-public endpoints' JSON body schemas**, since `OwnerId`/`IsAdmin` move
from body fields to server-derived values:

- `POST /assets`: body no longer accepts/requires `ownerId` — removed from the request schema
  entirely (was previously required). `CreateAssetRequest.OwnerId` is now populated from the
  caller's `sub` claim before the handler is invoked.
- `POST /assets/{id}/media/upload-request`, `/media/confirm`, `/submit-for-moderation`: their
  existing local per-endpoint `Body` records (added in F-13, e.g.
  `RequestMediaUploadBody(Guid OwnerId, string MimeType, long SizeBytes)`) drop the `OwnerId` field
  — becomes `RequestMediaUploadBody(string MimeType, long SizeBytes)`, etc. `OwnerId` sourced from
  `sub` claim when constructing the real `Request` record.
- `POST /assets/{id}/admin-review`: local `AdminReviewAssetBody` drops `IsAdmin` — becomes
  `AdminReviewAssetBody(bool Approve, string? Reason)`. `IsAdmin` is always `true` when this
  endpoint's `HandleAsync` runs at all, since the policy already rejected non-admins before the
  handler delegate executes.
- `POST /categories`: `CreateCategoryRequest`'s `IsAdmin` field is populated as `true`
  server-side — the request record itself is unchanged (still has the field, per "no handler
  signature changes" above), only the endpoint stops reading it from the body.
- `PATCH /categories/{id}`: same treatment as admin-review for its local `UpdateCategoryBody`.

**`GetAssetById`**: no body (it's a GET), but now requires authentication (was `AllowAnonymous`).
`GetAssetByIdRequest` gains two fields: `CallerId` (from `sub` claim) and `IsCallerAdmin` (from
`role` claim). Response shape (`GetAssetByIdResponse`) is unchanged.

**Not a breaking change:** `SearchAssets`, `ListCategories` — no body/auth changes, stay
`AllowAnonymous`.

## Validation Rules

| Rule | Enforcement point |
|---|---|
| Every non-public endpoint requires a valid, non-expired JWT | `.RequireAuthorization()` on the route (ASP.NET Core's built-in pipeline — 401 if missing/invalid, before the endpoint delegate runs at all) |
| Admin-only endpoints require `role` claim = `Admin` | Named authorization policy (`AdminOnly`), `.RequireAuthorization("AdminOnly")` — 403 if authenticated but wrong role |
| `sub` claim must be a valid `Guid` | Defensive check in the endpoint's `HandleAsync` before constructing the real `Request` — if identity-api ever issued a malformed `sub` (shouldn't happen, but this repo doesn't control that code), fail closed with a 401/500 rather than silently passing `Guid.Empty` as an `OwnerId` |

## Handler / Service Logic

No Application-layer handler logic changes. Ownership checks that already exist inside handlers
(e.g. `RequestMediaUploadHandler`'s `if (asset.OwnerId != request.OwnerId) return
Error.Forbidden(...)`) now compare against a `OwnerId` that's cryptographically guaranteed to be
the caller's real id (from a signed JWT) rather than a caller-supplied, spoofable body field — this
is the actual security improvement, not a new code path.

Each of the 7 affected write endpoints' `HandleAsync` gains one new step: extract `Guid ownerId`
from `httpContext.User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value` (parse to `Guid`,
defensive-fail per Validation Rules above) before constructing the real Application-layer `Request`
record. Admin endpoints don't need an explicit `IsAdmin` extraction — the policy having passed
already proves it; just pass a literal `true`.

**`GetAssetById` — the one real Application-layer change:** `GetAssetByIdRequest` becomes
`record GetAssetByIdRequest(Guid AssetId, Guid CallerId, bool IsCallerAdmin)`.
`GetAssetByIdHandler.HandleAsync` gains one check after loading the asset: if
`asset.Status != AssetStatus.Active && asset.OwnerId != request.CallerId && !request.IsCallerAdmin`,
return `Error.Forbidden(AssetErrorCodes.NotOwner, ...)` (reuse the existing error code, same
semantics as `RequestMediaUploadHandler`'s ownership check) before mapping to the response — an
`Active` asset is visible to anyone authenticated regardless of ownership, matching what
`SearchAssets` already exposes for the same status.

## Error Cases

| Scenario | HTTP status |
|---|---|
| No `Authorization` header / malformed JWT / expired token, on any endpoint except the 3 public ones | 401 (ASP.NET Core auth middleware, before endpoint code runs) |
| Valid JWT, but `role` claim ≠ `Admin`, on an admin-only endpoint | 403 (authorization middleware, `AdminOnly` policy) |
| Valid JWT, `sub` claim missing or not a parseable `Guid` (identity-api bug, shouldn't happen) | 401 — defensive, not a crash |
| `GetAssetById` on a non-`Active` asset, caller is neither owner nor admin | 403 (new — `GetAssetByIdHandler`'s new ownership check, `ErrorType.Forbidden` → already-fixed 403 mapping from F-13) |
| Everything else (ownership mismatch inside a handler, validation failures, not-found) | **Unchanged** — same `ErrorOr`→`ToProblem` mapping as today |

## Testing Strategy

**Integration tests** (`03-tests/05-Integration/`, extending `AssetEndpointsTests.cs`/
`CategoryEndpointsTests.cs`): `CustomWebApplicationFactory`'s `CreateClient()` calls need a way to
attach a JWT. Since JWT signing needs an RSA private key and this repo only holds identity-api's
*public* key (by design — ADR-AR-001, this repo never has the private key), tests must generate
their own self-signed RSA keypair and either (a) override `TokenValidationParameters.IssuerSigningKey`
in the test host to trust that test-only key (`ConfigureTestServices`, same pattern already used for
the in-memory repository fakes), or (b) inject a pre-built `ClaimsPrincipal` directly via a test
authentication handler (`AddAuthentication(TestScheme).AddScheme<TestAuthHandler>(...)` swapped in
for `ConfigureTestServices`, a well-established ASP.NET Core testing pattern) — **(b) is
simpler and doesn't require the test host to also mirror RS256 signing**, recommended unless Design
finds a reason (a) is needed.

Required cases per previously-anonymous endpoint: 401 with no token, 401 with expired/malformed
token, and (for admin endpoints) 403 with a valid non-admin token, plus every existing happy-path
test updated to attach a valid token instead of a body-supplied `OwnerId`/`IsAdmin`. `GetAssetById`
additionally needs: `Active` asset visible to any authenticated caller; `Draft`/`PendingModeration`
asset visible to its owner; visible to an admin regardless of owner; 403 for a different
non-admin caller.

**Unit tests:** `GetAssetByIdHandlerTests.cs` (already exists, F-13) gets 2 new cases for the
ownership-gate branch — non-owner/non-admin on a non-`Active` asset → `Forbidden`; owner or admin
on a non-`Active` asset → success. Everything else needs no handler code changes.

## Open Questions

- ~~`[blocking]` GetAssetById public vs. gated~~ — **RESOLVED this session**: owner-or-admin-gated
  for non-`Active` assets, confirmed by explicit user decision. See Domain/Module and
  Handler/Service Logic.
- `[non-blocking]` Whether to also update `SearchAssets`'/`ListCategories`' `AllowAnonymous` — no,
  per ROADMAP these are meant to stay public (asset search / category listing is core marketplace
  browsing, not owner data) — confirming this reading is correct rather than silently assuming.
- `[non-blocking]` No refresh/re-auth flow concern here — token expiry (15 min, identity-api's
  `TokenPolicyConstants.AccessTokenMinutes`) just results in a 401 from this API; refresh is
  identity-api's/the client's problem, out of scope.
