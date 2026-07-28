locals {
  prefix = "${var.app_name}-asset-registry-${var.environment}"

  common_tags = {
    Application = var.app_name
    Environment = var.environment
    ManagedBy   = "terraform"
  }
}

provider "aws" {
  region  = var.aws_region
  profile = "rentifyx-admin"

  default_tags {
    tags = local.common_tags
  }
}

data "aws_caller_identity" "main" {}

# Cross-repo: rentifyx-platform's VPC/subnets and the self-hosted Kafka
# broker's bootstrap address, via terraform_remote_state rather than
# duplicating either by hand and risking drift. Read-only - this repo's own
# AWS credentials already have access to that state (same account/bucket
# this repo's own backend uses). The Kafka value is wrapped in try(..., "")
# since rentifyx-platform's network/kafka modules may not always be applied
# when this repo's own apply runs.
data "terraform_remote_state" "platform" {
  backend = "s3"

  config = {
    bucket = "rentifyx-tfstate-166613156216"
    key    = "platform/terraform.tfstate"
    region = "us-east-1"
  }
}

# Cross-repo: the asset media S3 bucket is owned by rentifyx-ai-services, not
# here - the service reacting to S3 ObjectCreated events (Moderation/
# Enrichment/Dedupe) owns the bucket those events fire from; this repo only
# writes objects and generates presigned URLs against it, so it doesn't
# matter which repo owns the bucket resource. This repo previously declared
# its own separate module.media_bucket, which would have created a second
# bucket the Moderation/Dedupe S3 trigger never watches - a real conflict,
# flagged but unresolved in iac/README.md until fixed 2026-07-27.
data "terraform_remote_state" "ai_services" {
  backend = "s3"

  config = {
    bucket = "rentifyx-tfstate-166613156216"
    key    = "ai-services/terraform.tfstate"
    region = "us-east-1"
  }
}

module "dynamodb" {
  source      = "./modules/dynamodb"
  prefix      = local.prefix
  environment = var.environment
}

module "kms" {
  source      = "./modules/kms"
  prefix      = local.prefix
  environment = var.environment
}

module "secrets" {
  source      = "./modules/secrets"
  environment = var.environment
  kms_key_arn = module.kms.key_arn
}

locals {
  # "" when rentifyx-ai-services hasn't been applied - lets this repo's
  # EC2/DynamoDB/IAM stand up independently for testing concerns unrelated to
  # media uploads (see modules/iam's dynamic S3MediaAccess statement).
  media_bucket_arn = try(data.terraform_remote_state.ai_services.outputs.media_bucket_arn, "")
  media_bucket_id  = try(data.terraform_remote_state.ai_services.outputs.media_bucket_id, "")
}

module "iam" {
  source                    = "./modules/iam"
  prefix                    = local.prefix
  table_arn                 = module.dynamodb.table_arn
  kms_key_arn               = module.kms.key_arn
  jwt_public_key_secret_arn = module.secrets.jwt_public_key_secret_arn
  media_bucket_arn          = local.media_bucket_arn
}

# The SSM parameter itself only exists once rentifyx-platform's module.kafka
# has been applied - try() so this repo's own plan/apply doesn't hard-fail
# before that. Without a real value here, this repo's OutboxPublisher/
# OwnerStatusConsumer/ModerationVerdictConsumer all fail to construct their
# Kafka clients at boot.
locals {
  kafka_ssm_parameter_path = try(data.terraform_remote_state.platform.outputs.kafka_ssm_parameter_path, "")
}

data "aws_ssm_parameter" "kafka_bootstrap_servers" {
  count           = var.enable_ec2 && local.kafka_ssm_parameter_path != "" ? 1 : 0
  name            = local.kafka_ssm_parameter_path
  with_decryption = true
}

module "ec2" {
  count = var.enable_ec2 ? 1 : 0

  source                  = "./modules/ec2"
  prefix                  = local.prefix
  environment             = var.environment
  policy_arn              = module.iam.policy_arn
  aws_region              = var.aws_region
  dynamodb_table_name     = module.dynamodb.table_name
  media_bucket_name       = local.media_bucket_id
  ssh_key_name            = var.ssh_key_name
  kafka_bootstrap_servers = try(data.aws_ssm_parameter.kafka_bootstrap_servers[0].value, "")
  vpc_id                  = data.terraform_remote_state.platform.outputs.vpc_id
  subnet_id               = data.terraform_remote_state.platform.outputs.public_subnets[0]
}

module "github_actions" {
  count = var.enable_ec2 && var.enable_github_actions ? 1 : 0

  source             = "./modules/github-actions"
  prefix             = local.prefix
  github_repo        = var.github_repo
  ecr_repository_arn = module.ec2[0].ecr_repository_arn
  ec2_instance_arn   = "arn:aws:ec2:${var.aws_region}:${data.aws_caller_identity.main.account_id}:instance/${module.ec2[0].instance_id}"
}
