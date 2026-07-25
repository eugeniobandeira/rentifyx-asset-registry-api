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

    resources = [var.secret_arn]
  }

  statement {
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

resource "aws_iam_policy" "asset_registry_api" {
  name        = "${var.prefix}-api-policy"
  description = "Least-privilege policy for the RentifyX Asset Registry API"
  policy      = data.aws_iam_policy_document.asset_registry_api.json
}
