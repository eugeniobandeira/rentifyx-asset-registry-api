variable "prefix" {
  description = "Resource name prefix"
  type        = string
}

variable "environment" {
  description = "Deployment environment"
  type        = string
}

variable "policy_arn" {
  description = "ARN of the least-privilege IAM policy to attach to the instance profile"
  type        = string
}

variable "aws_region" {
  description = "AWS region"
  type        = string
}

variable "dynamodb_table_name" {
  description = "DynamoDB asset-registry table name"
  type        = string
}

variable "media_bucket_name" {
  description = "S3 media bucket name"
  type        = string
}

variable "ssh_key_name" {
  description = "EC2 key pair name for SSH access (leave empty to disable SSH)"
  type        = string
  default     = ""
}

variable "vpc_id" {
  description = "VPC ID to provision the security group in - rentifyx-platform's VPC, read via terraform_remote_state, so this instance can reach the self-hosted Kafka broker (VPC-internal only)."
  type        = string
}

variable "subnet_id" {
  description = "Subnet ID to provision the instance in - one of rentifyx-platform's public subnets, read via terraform_remote_state."
  type        = string
}

variable "kafka_bootstrap_servers" {
  description = <<-EOT
    Self-hosted Kafka broker's bootstrap address (host:port, PLAINTEXT),
    read from rentifyx-platform's SSM parameter and passed into the
    container as Kafka__BootstrapServers. Empty string disables this env
    var - used until rentifyx-platform's kafka module is actually applied
    (the SSM parameter doesn't exist yet). Without a real value, this
    repo's OutboxPublisher/OwnerStatusConsumer/ModerationVerdictConsumer
    all fail to construct their Kafka clients at boot.
  EOT
  type        = string
  default     = ""
}
