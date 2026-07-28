# Infrastructure as Code

## Current state (2026-07-25): Terraform written, `validate`/`plan` clean — not yet applied to real AWS

`iac/terraform/` now has a full module set, mirroring `rentifyx-identity-api`'s and
`rentifyx-communications-api`'s proven pattern (both applied to real AWS multiple times), adapted
to this repo's actual schema/config keys (verified against `DynamoDbKeys.cs`,
`LocalStackFixture.cs`, `ConfigurationKeys.cs`, `appsettings.json` — not assumed):

```
iac/terraform/
├── modules/
│   ├── dynamodb/         # single table + GSI1-GSI4, matches LocalStackFixture.cs exactly
│   ├── kms/               # encryption key for the table + the app secret
│   ├── secrets/           # ONE secret (rentifyx/asset-registry/{environment}/jwt-public-key),
│   │                      # plain-string value, not a JSON blob - matches communications-api's
│   │                      # per-credential pattern (refactored 2026-07-28, was a combined JSON blob)
│   ├── media-bucket/      # S3 bucket for presigned-URL asset uploads (ADR-AR-005)
│   ├── iam/               # least-privilege policy: DynamoDB, KMS, Secrets Manager, S3
│   ├── ec2/               # EC2 + ECR, ~/ec2/userdata.sh.tpl already has the SSM-Agent-install
│   │                      # and shell-variable-Kafka-env fixes found the hard way in the sibling
│   │                      # repos this same session - do not regress those
│   └── github-actions/    # OIDC deploy role (create_oidc_provider = false, platform owns it)
├── backend.tf / main.tf / variables.tf / outputs.tf
```

`terraform validate` passes. A real `terraform plan` (against actual AWS credentials, not just
`-backend=false`) resolves cleanly: 10 resources with `-var="enable_ec2=false"` (DynamoDB/KMS/
Secrets/S3/IAM only), 18 with EC2 included — the only two plan-time errors are the *expected* ones
when `rentifyx-platform`'s own infra is currently torn down (its SSM Kafka parameter and the
shared GitHub OIDC provider don't exist right now — not a bug in this repo's config, see
`rentifyx-platform`'s own STATE.md for its teardown/reapply cycle).

**Not yet done, tracked as follow-up, not silently assumed:**

- Real `terraform apply` against AWS — this is a real-cost, real-infra action; do it deliberately,
  with the same "confirm before applying" discipline used across the other RentifyX repos this
  session, not as a side effect of writing the config
- `Jwt:PublicKeyPem`'s placeholder needs the real value filled at deploy time (identity-api's
  matching RS256 public key)
- Kafka topic provisioning for this repo's own topics (`AssetCreated`, `AssetMediaUploaded`,
  `AssetPublished`, `AssetSuspended` outbound; `user-lifecycle-events`, `asset-media-moderated`
  inbound) — same open question as before, not resolved by this IaC slice
- ~~Known, flagged cross-repo conflict, not resolved: `rentifyx-ai-services` already built its own
  `media-bucket` module for the same domain concept~~ — **RESOLVED 2026-07-27.** This repo's own
  `modules/media-bucket` was removed entirely; `main.tf` now reads the bucket id/ARN from
  `rentifyx-ai-services`'s state via `data.terraform_remote_state.ai_services` (that repo's own
  root `outputs.tf` gained `media_bucket_id`/`media_bucket_arn` for exactly this). The service
  reacting to S3 `ObjectCreated` events (Moderation/Enrichment/Dedupe) owns the bucket those events
  fire from — this repo only writes objects and generates presigned URLs, so it doesn't matter
  which repo owns the resource. Found while auditing before a real full-stack deploy: applying this
  repo's old config as-is would have created a second bucket the S3 trigger never watches, silently
  breaking the entire moderation/dedupe pipeline. **Deploy order implication:** `rentifyx-ai-services`
  must now be applied before this repo, not just before/independently of it.
- Kubernetes/Helm (`k8s/`) and observability/SLOs (ROADMAP's other M6 features) — untouched by
  this slice

## The pattern this follows

- `rentifyx-identity-api/iac/terraform/`
- `rentifyx-communications-api/iac/terraform/`

Full spec: `.specs/features/e06-iac-production/spec.md`.

## Windows / Git Bash gotchas (deploying from this OS)

- **MSYS path conversion silently mangles any argument starting with `/`** — `aws ssm get-parameter --name "/rentifyx/..."` or `aws logs delete-log-group --log-group-name "/aws/lambda/..."` get rewritten to a Windows path before AWS ever sees them, producing misleading errors (`ParameterNotFound` for a parameter that exists, `Invalid...` for a log group that exists). Prefix the command with `MSYS_NO_PATHCONV=1` whenever an argument starts with `/`.
- A stale `AWS_ACCESS_KEY_ID`/`AWS_SECRET_ACCESS_KEY`/`AWS_SESSION_TOKEN` in the shell session silently overrides `--profile`/`AWS_PROFILE` (SDK credential-resolution order puts env vars first). Prefix real commands with `env -u AWS_ACCESS_KEY_ID -u AWS_SECRET_ACCESS_KEY -u AWS_SESSION_TOKEN AWS_PROFILE=rentifyx-admin AWS_SDK_LOAD_CONFIG=1` to guarantee the right credentials are used.

## Do not

- Do not assume this has been applied to real AWS just because the Terraform exists and validates
  — check for a real `terraform apply` record (this file, STATE.md, or `terraform state list`
  against the real backend) before assuming any resource actually exists in the account
- Do not assume LocalStack/Testcontainers config in `03-tests/04-Repositories/` implies any real
  AWS provisioning — those are local-only test doubles used for automated tests
