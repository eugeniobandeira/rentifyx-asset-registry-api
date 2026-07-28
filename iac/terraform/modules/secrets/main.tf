# Raw string secret (the PEM itself, no JSON wrapper) - matches
# rentifyx-communications-api's one-secret-per-credential pattern.
# identity-api's real RS256 public key, needed to validate incoming JWTs
# (ADR-AR-001). Real value filled at deploy time - never a real secret
# value in source.
resource "aws_secretsmanager_secret" "jwt_public_key" {
  name        = "rentifyx/asset-registry/${var.environment}/jwt-public-key"
  description = "identity-api's RS256 public key (PEM), used to validate incoming JWTs"
  kms_key_id  = var.kms_key_arn

  recovery_window_in_days = 0

  tags = {
    Environment = var.environment
    ManagedBy   = "terraform"
  }
}

resource "aws_secretsmanager_secret_version" "jwt_public_key" {
  secret_id     = aws_secretsmanager_secret.jwt_public_key.id
  secret_string = "REPLACE_AT_DEPLOY_TIME"

  lifecycle {
    ignore_changes = [secret_string]
  }
}
