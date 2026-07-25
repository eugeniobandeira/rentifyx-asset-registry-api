output "secret_arn" {
  value = aws_secretsmanager_secret.asset_registry.arn
}

output "secret_name" {
  value = aws_secretsmanager_secret.asset_registry.name
}
