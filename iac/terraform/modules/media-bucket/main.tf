# Asset media bucket - owned by this repo since it's the service that issues
# presigned upload URLs (RequestMediaUploadHandler/S3MediaStorageService,
# ADR-AR-005). NOTE: rentifyx-ai-services also built its own media-bucket
# module for the same domain concept (its Moderation Lambda reads the
# uploaded object) - this is a known, flagged cross-repo duplication, not
# resolved here. See .specs/features/e06-iac-production/spec.md's Open
# Questions.
resource "aws_s3_bucket" "media" {
  bucket = var.bucket_name

  tags = {
    Environment = var.environment
    ManagedBy   = "terraform"
  }
}

# Private by default - the app only ever hands out short-lived presigned
# PUT/GET URLs (ADR-AR-005), never a public bucket policy or ACL.
resource "aws_s3_bucket_public_access_block" "media" {
  bucket = aws_s3_bucket.media.id

  block_public_acls       = true
  block_public_policy     = true
  ignore_public_acls      = true
  restrict_public_buckets = true
}

resource "aws_s3_bucket_versioning" "media" {
  bucket = aws_s3_bucket.media.id

  versioning_configuration {
    status = "Enabled"
  }
}

resource "aws_s3_bucket_server_side_encryption_configuration" "media" {
  bucket = aws_s3_bucket.media.id

  rule {
    apply_server_side_encryption_by_default {
      sse_algorithm = "AES256"
    }
  }
}
