# Spec: M6 — IaC & Production Readiness (initial slice)

## Summary

Closes G-007: this repo has zero Terraform. Builds the same module pattern already proven in
`rentifyx-identity-api`/`rentifyx-communications-api` (both fully applied to real AWS multiple
times), adapted to this repo's actual schema/config keys — verified against the real source
(`DynamoDbKeys.cs`, `LocalStackFixture.cs`, `ConfigurationKeys.cs`, `appsettings.json`), not
assumed from the sibling repos alone.

## Scope

- `modules/dynamodb` — single table + 4 GSIs (PK/SK, GSI1–GSI4, all `ALL` projection), matching
  `LocalStackFixture.cs`'s `CreateTableRequest` exactly (the authoritative schema source, since
  it's what the real repository code is tested against)
- `modules/kms` — encryption key for the DynamoDB table and the Secrets Manager secret
- `modules/secrets` — **one combined JSON secret** at `rentifyx/asset-registry/{environment}`
  (not per-key secrets like `communications-api`) — matches `appsettings.json`'s
  `AWS:SecretsManager:SecretName` and `SecretsManagerConfigurationProvider`'s single-secret-load
  behavior. Contains `Jwt:PublicKeyPem` (identity-api's real RS256 public key — placeholder at
  apply time, filled at deploy time, same `REPLACE_AT_DEPLOY_TIME` pattern as identity-api's
  private key secret)
- `modules/media-bucket` — S3 bucket for asset media uploads (presigned URLs, ADR-AR-005), private
  by default, versioned. **Flagged, not silently duplicated:** `rentifyx-ai-services` already
  created its own `media-bucket` module for the same domain concept (its own Moderation Lambda
  reads uploaded images via S3 `ObjectCreated` events) — see Open Questions below.
- `modules/iam` — least-privilege policy: DynamoDB (table + all 4 GSI indexes), KMS
  encrypt/decrypt/generate-data-key, Secrets Manager `GetSecretValue` (the one combined secret),
  S3 (`GetObject`/`PutObject` on the media bucket, scoped to `${bucket_arn}/*`)
- `modules/ec2` — EC2 instance + ECR repo, mirroring `communications-api`'s module exactly (same
  userdata bugs already found and fixed there this session — SSM Agent explicit install, Kafka env
  var built as a shell variable not inlined in the `docker run` backslash-continuation). Env vars
  match this repo's real `ConfigurationKeys.cs` (double-underscore ASP.NET Core binding):
  `AWS__Region`, `AWS__DynamoDb__TableName`, `AWS__S3__BucketName`, `Kafka__BootstrapServers` — not
  `ConnectionStrings__kafka` (that's identity-api/comms-api's key, this repo's is different)
- `modules/github-actions` — OIDC deploy role, `create_oidc_provider = false` (platform already
  owns the shared provider)
- Root `backend.tf`/`main.tf`/`variables.tf`/`outputs.tf` — same `terraform_remote_state` read of
  `rentifyx-platform` for `vpc_id`/`public_subnets`/`kafka_ssm_parameter_path`, same
  `enable_ec2`/`enable_github_actions` toggles

## Explicitly out of scope this slice

- Kubernetes/Helm (`k8s/` — ROADMAP's M6 also lists this, deferred)
- SLOs/observability alerting (ROADMAP's M6 "Observability" feature, deferred)
- Actually applying this to real AWS (build + `validate`/`plan` only, unless separately requested
  and authorized — real `apply` is a real-cost, real-infra action per this session's own established
  pattern of asking first)
- G-005 (owner-status cache backfill) — unrelated, tracked separately

## Open Questions

- `[non-blocking]` **Cross-repo media bucket duplication.** `rentifyx-ai-services` already built
  its own `media-bucket` module (`iac/modules/media-bucket`, applied for real once during that
  repo's own 2026-07-24 live-deploy test, then torn down) on the reasoning that the bucket is
  "domain-specific to AI-services." This repo's own `iac/README.md` says the *opposite* — the
  service that issues presigned upload URLs (this one, via `RequestMediaUploadHandler`/
  `S3MediaStorageService`) should own the bucket. Building this repo's own bucket now, per its own
  README and ADR-AR-005, rather than resolving the cross-repo conflict — that needs a
  cross-repo architecture decision (which repo's bucket is canonical, or do both point at one
  bucket via `terraform_remote_state`) that's out of scope for standing up this repo's own IaC.
  Flagged here so it isn't silently forgotten.
- `[non-blocking]` Real `Jwt:PublicKeyPem` value: identity-api's current RSA keypair was generated
  fresh this session and its infra has since been destroyed — a fresh keypair will exist again the
  next time identity-api is deployed for real. This repo's secret placeholder needs the *matching*
  public key at deploy time, not an arbitrary one.
