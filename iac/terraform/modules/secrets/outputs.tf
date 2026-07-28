output "jwt_public_key_secret_arn" {
  value = aws_secretsmanager_secret.jwt_public_key.arn
}

output "jwt_public_key_secret_name" {
  value = aws_secretsmanager_secret.jwt_public_key.name
}
