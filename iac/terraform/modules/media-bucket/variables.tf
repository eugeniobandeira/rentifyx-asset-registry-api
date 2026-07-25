variable "bucket_name" {
  description = "Globally-unique S3 bucket name for asset media (photos/videos uploaded via presigned URL)"
  type        = string
}

variable "environment" {
  type = string
}
