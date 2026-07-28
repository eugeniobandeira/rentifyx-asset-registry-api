using System.Security.Cryptography;
using Amazon;
using Amazon.DynamoDBv2;
using Amazon.DynamoDBv2.DataModel;
using Amazon.S3;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using RentifyxAssetRegistry.Domain.Interfaces.Asset;
using RentifyxAssetRegistry.Domain.Interfaces.Category;
using RentifyxAssetRegistry.Domain.Interfaces.Media;
using RentifyxAssetRegistry.Infrastructure.Configuration;
using RentifyxAssetRegistry.Infrastructure.Constants;
using RentifyxAssetRegistry.Infrastructure.Persistence;
using RentifyxAssetRegistry.Infrastructure.Storage;

namespace RentifyxAssetRegistry.IoC;

internal static class InfrastructureDependencyInjection
{
    internal static IServiceCollection Register(
        IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddJwtAuthentication(configuration);
        services.AddMediaStorage(configuration);
        services.AddDynamoDb(configuration);

        return services;
    }

    private static void AddMediaStorage(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.Configure<MediaStorageOptions>(options =>
        {
            options.BucketName = configuration[ConfigurationKeys.AwsS3BucketName] ?? string.Empty;

            string? expirySeconds = configuration[ConfigurationKeys.AwsS3PresignedUrlExpirySeconds];

            if (int.TryParse(expirySeconds, out int parsedExpirySeconds))
            {
                options.PresignedUrlExpirySeconds = parsedExpirySeconds;
            }
        });

        services.AddSingleton<IAmazonS3>(_ =>
        {
            string? serviceUrl = configuration[ConfigurationKeys.AwsS3ServiceUrl];

            AmazonS3Config s3Config = new();

            if (!string.IsNullOrEmpty(serviceUrl))
            {
                s3Config.ServiceURL = serviceUrl;
                s3Config.ForcePathStyle = true;
            }
            else
            {
                s3Config.RegionEndpoint = Amazon.RegionEndpoint.GetBySystemName(
                    configuration[ConfigurationKeys.AwsRegion] ?? ConfigurationKeys.DefaultAwsRegion);
            }

            return new AmazonS3Client(s3Config);
        });

        services.AddScoped<IMediaStorageService, S3MediaStorageService>();
    }

    private static void AddDynamoDb(this IServiceCollection services, IConfiguration configuration)
    {
        DynamoDbOptions options = new()
        {
            TableName = configuration[ConfigurationKeys.DynamoDbTableName] ?? "AssetRegistry",
            Region = configuration[ConfigurationKeys.DynamoDbRegion]
                ?? configuration[ConfigurationKeys.AwsRegion]
                ?? ConfigurationKeys.DefaultAwsRegion,
            ServiceUrl = configuration[ConfigurationKeys.DynamoDbServiceUrl]
        };

        services.AddSingleton(options);

        services.AddSingleton<IAmazonDynamoDB>(_ =>
        {
            AmazonDynamoDBConfig clientConfig = new()
            {
                RegionEndpoint = RegionEndpoint.GetBySystemName(options.Region)
            };

            if (!string.IsNullOrWhiteSpace(options.ServiceUrl))
                clientConfig.ServiceURL = options.ServiceUrl;

            return new AmazonDynamoDBClient(clientConfig);
        });

        services.AddSingleton<IDynamoDBContext>(sp =>
            new DynamoDBContextBuilder()
                .WithDynamoDBClient(() => sp.GetRequiredService<IAmazonDynamoDB>())
                .Build());

        services.AddScoped<IAssetRepository, DynamoDbAssetRepository>();
        services.AddScoped<ICategoryRepository, DynamoDbCategoryRepository>();
        services.AddScoped<IOwnerStatusValidator, DynamoDbOwnerStatusValidator>();
        services.AddScoped<IOwnerStatusCacheWriter, DynamoDbOwnerStatusValidator>();
    }

    private static void AddJwtAuthentication(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                string? pem = configuration[ConfigurationKeys.JwtPublicKeyPem];

                TokenValidationParameters parameters = new()
                {
                    ValidIssuer = configuration[ConfigurationKeys.JwtIssuer],
                    ValidAudience = configuration[ConfigurationKeys.JwtAudience],
                    ValidateLifetime = true,
                    ClockSkew = TimeSpan.Zero,
                    // identity-api's TokenService issues the role claim as the bare "role" type,
                    // not ClaimTypes.Role - without this, IsInRole/RequireRole silently always
                    // return false instead of throwing, so it must be set explicitly.
                    RoleClaimType = "role"
                };

                if (!string.IsNullOrWhiteSpace(pem))
                {
                    RSA rsa = RSA.Create();
                    rsa.ImportFromPem(pem.AsSpan());
                    parameters.IssuerSigningKey = new RsaSecurityKey(rsa);
                }

                options.TokenValidationParameters = parameters;

                // Force the legacy JwtSecurityTokenHandler instead of the default
                // JsonWebTokenHandler-based TokenHandlers pipeline. The default handler throws
                // "IDX14102: Unable to decode the header ... as Base64Url encoded string" on
                // every real, well-formed, correctly-signed RS256 token in this exact package
                // combination (Microsoft.AspNetCore.Authentication.JwtBearer 10.0.9,
                // Microsoft.IdentityModel.Tokens 8.4.0, .NET 10 preview SDK
                // 10.0.400-preview.0.26322.102) - confirmed via a live deploy: the identical
                // token that fails against JsonWebTokenHandler parses and validates correctly
                // both standalone (isolated console repro, same package versions) and against
                // this legacy handler in the real running pipeline. A tampered/invalid token is
                // still correctly rejected with 401 under this handler - this is not a bypass.
                // Root cause not fully isolated to a specific line in Microsoft.IdentityModel's
                // source; revisit if a stable (non-preview) .NET 10 SDK changes this behavior.
                options.UseSecurityTokenValidators = true;
#pragma warning disable CS0618 // SecurityTokenValidators is obsolete in favor of TokenHandlers - see comment above for why this is deliberate
                options.SecurityTokenValidators.Clear();
                options.SecurityTokenValidators.Add(new System.IdentityModel.Tokens.Jwt.JwtSecurityTokenHandler());
#pragma warning restore CS0618
            });

        services.AddAuthorizationBuilder()
            .AddPolicy("AdminOnly", policy => policy.RequireRole("Admin"));
    }
}
