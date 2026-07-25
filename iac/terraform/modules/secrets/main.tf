# One combined JSON secret, not per-key secrets - SecretsManagerConfigurationProvider.Load()
# loads exactly one secret (named by AWS:SecretsManager:SecretName, "rentifyx/asset-registry/
# {environment}" in appsettings.json) and merges its JSON body as flat config keys. This differs
# from rentifyx-communications-api's pattern (one secret per key) - match this repo's own
# ConfigurationKeys.cs, not the sibling repo's convention.
resource "aws_secretsmanager_secret" "asset_registry" {
  name        = "rentifyx/asset-registry/${var.environment}"
  description = "Combined app secrets for RentifyxAssetRegistry.Api, loaded via SecretsManagerConfigurationProvider"
  kms_key_id  = var.kms_key_arn

  recovery_window_in_days = 0

  tags = {
    Environment = var.environment
    ManagedBy   = "terraform"
  }
}

# Jwt:PublicKeyPem - identity-api's real RS256 public key, needed to validate incoming JWTs
# (ADR-AR-001). Real value filled at deploy time, matching identity-api's own
# Jwt:PrivateKeyPem placeholder pattern - never a real secret value in source.
resource "aws_secretsmanager_secret_version" "asset_registry" {
  secret_id = aws_secretsmanager_secret.asset_registry.id
  secret_string = jsonencode({
    "Jwt:PublicKeyPem" = "REPLACE_AT_DEPLOY_TIME"
  })

  lifecycle {
    ignore_changes = [secret_string]
  }
}
