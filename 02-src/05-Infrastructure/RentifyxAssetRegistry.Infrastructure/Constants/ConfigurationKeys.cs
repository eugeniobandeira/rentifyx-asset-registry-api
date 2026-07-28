namespace RentifyxAssetRegistry.Infrastructure.Constants;

public static class ConfigurationKeys
{
    public const string JwtPublicKeyPem = "Jwt:PublicKeyPem";
    public const string JwtIssuer = "Jwt:Issuer";
    public const string JwtAudience = "Jwt:Audience";
    public const string AwsRegion = "AWS:Region";
    // Raw string secret (the PEM itself), not a JSON blob - directly
    // inspectable via `aws secretsmanager get-secret-value`.
    public const string AwsSecretsManagerJwtPublicKeySecretName = "AWS:SecretsManager:JwtPublicKeySecretName";
    public const string AwsS3BucketName = "AWS:S3:BucketName";
    public const string AwsS3PresignedUrlExpirySeconds = "AWS:S3:PresignedUrlExpirySeconds";
    public const string AwsS3ServiceUrl = "AWS:S3:ServiceUrl";

    public const string DynamoDbTableName = "AWS:DynamoDb:TableName";
    public const string DynamoDbRegion = "AWS:DynamoDb:Region";
    public const string DynamoDbServiceUrl = "AWS:DynamoDb:ServiceUrl";

    public const string KafkaBootstrapServers = "Kafka:BootstrapServers";
    public const string KafkaOwnerStatusConsumerGroupId = "Kafka:OwnerStatusConsumer:GroupId";
    public const string KafkaModerationVerdictConsumerGroupId = "Kafka:ModerationVerdictConsumer:GroupId";

    public const string OutboxPollIntervalSeconds = "Outbox:PollIntervalSeconds";
    public const string OutboxBatchSize = "Outbox:BatchSize";
    public const string OutboxMaxRetries = "Outbox:MaxRetries";

    public const string RequestSizeLimitMaxBytes = "RequestSizeLimit:MaxBytes";

    public const string DefaultAwsRegion = "sa-east-1";
    public const string TestingEnvironment = "Testing";
}
