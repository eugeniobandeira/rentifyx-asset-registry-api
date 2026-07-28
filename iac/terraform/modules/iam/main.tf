data "aws_iam_policy_document" "asset_registry_api" {
  statement {
    sid    = "DynamoDBAccess"
    effect = "Allow"

    actions = [
      "dynamodb:GetItem",
      "dynamodb:PutItem",
      "dynamodb:UpdateItem",
      "dynamodb:DeleteItem",
      "dynamodb:Query",
    ]

    resources = [
      var.table_arn,
      "${var.table_arn}/index/*",
    ]
  }

  statement {
    sid    = "KMSAccess"
    effect = "Allow"

    actions = [
      "kms:Decrypt",
      "kms:Encrypt",
      "kms:GenerateDataKey",
    ]

    resources = [var.kms_key_arn]
  }

  statement {
    sid    = "SecretsManagerAccess"
    effect = "Allow"

    actions = ["secretsmanager:GetSecretValue"]

    resources = [var.jwt_public_key_secret_arn]
  }

  # Conditional, not a plain statement - var.media_bucket_arn is "" when
  # rentifyx-ai-services (the repo that owns the media bucket) hasn't been
  # applied, e.g. when standing up just this repo's EC2/DynamoDB/IAM to test
  # something unrelated to media uploads (JWT auth, etc). A plain statement
  # would emit an invalid "/*" resource ARN and fail apply outright; this
  # just omits S3 access entirely until a real bucket ARN is available.
  dynamic "statement" {
    for_each = var.media_bucket_arn != "" ? [1] : []
    content {
      sid    = "S3MediaAccess"
      effect = "Allow"

      # RequestMediaUploadHandler/S3MediaStorageService only ever generates
      # presigned PUT/GET URLs against object keys - no ListBucket/Delete
      # needed by the running app.
      actions = [
        "s3:PutObject",
        "s3:GetObject",
      ]

      resources = ["${var.media_bucket_arn}/*"]
    }
  }
}

resource "aws_iam_policy" "asset_registry_api" {
  name        = "${var.prefix}-api-policy"
  description = "Least-privilege policy for the RentifyX Asset Registry API"
  policy      = data.aws_iam_policy_document.asset_registry_api.json
}
