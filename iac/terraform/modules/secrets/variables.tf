variable "environment" {
  type = string
}

variable "kms_key_arn" {
  description = "ARN of the KMS key used to encrypt the secret at rest"
  type        = string
}
