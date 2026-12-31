using Amazon;
using Amazon.Runtime;
using Amazon.RuntimeDependencies;
using Amazon.S3;
using Amazon.SecurityToken;
using Microsoft.Extensions.Configuration;

namespace EByte.Fily.Plugins.S3Blobs;

/// <summary>The plug-in's settings, below <c>Fily:S3Blobs</c>.</summary>
internal sealed class S3BlobsSettings
{
    /// <summary>The configuration section of the plug-in.</summary>
    public const string Section = "Fily:S3Blobs";

    /// <summary>The smallest part size S3 accepts for every part but the last.</summary>
    public const int MinimumPartSizeMiB = 5;

    /// <summary>The largest part size: every request of an upload holds one part in memory.</summary>
    public const int MaximumPartSizeMiB = 512;

    /// <summary>Gets the bucket that holds the blobs; it must exist.</summary>
    public required string Bucket { get; init; }

    /// <summary>Gets the prefix of every object key, such as <c>fily/</c>; empty for none.</summary>
    public required string KeyPrefix { get; init; }

    /// <summary>Gets the size of the parts of a multipart upload in bytes.</summary>
    public required int PartSize { get; init; }

    /// <summary>Reads the settings and creates the client.</summary>
    /// <param name="configuration">The host's configuration.</param>
    /// <returns>The settings and a client that the caller disposes.</returns>
    /// <exception cref="InvalidOperationException">A setting is missing or invalid.</exception>
    public static (S3BlobsSettings Settings, AmazonS3Client AmazonS3Client) Read(IConfiguration configuration)
    {
        var s3BlobsOptions = configuration.GetSection(Section).Get<S3BlobsOptions>() ?? new S3BlobsOptions();
        var bucket = s3BlobsOptions.Bucket;
        if (string.IsNullOrWhiteSpace(bucket))
        {
            throw new InvalidOperationException($"Set {Section}:Bucket to the bucket that holds the blobs.");
        }

        var partSizeMiB = s3BlobsOptions.PartSizeMiB;
        if (partSizeMiB is < MinimumPartSizeMiB or > MaximumPartSizeMiB)
        {
            throw new InvalidOperationException($"{Section}:PartSizeMiB must be between {MinimumPartSizeMiB} and {MaximumPartSizeMiB}.");
        }

        var serviceUrl = s3BlobsOptions.ServiceUrl;
        var region = s3BlobsOptions.Region;

        // For every client of the SDK, not only the S3 client: the default credentials can come from AWS STS.
        AWSConfigs.HttpClientFactory = s3BlobsOptions.CheckCertificateRevocation ? new RevocationCheckingHttpClientFactory() : null;
        var amazonS3Config = new AmazonS3Config
        {
            // S3-compatible servers (MinIO, Ceph, SeaweedFS, Garage) mostly lack virtual-host buckets
            // and the newer checksums the SDK sends by default.
            ForcePathStyle = s3BlobsOptions.ForcePathStyle ?? !string.IsNullOrWhiteSpace(serviceUrl),
            RequestChecksumCalculation = RequestChecksumCalculation.WHEN_REQUIRED,
            ResponseChecksumValidation = ResponseChecksumValidation.WHEN_REQUIRED,
        };
        if (!string.IsNullOrWhiteSpace(serviceUrl))
        {
            amazonS3Config.ServiceURL = serviceUrl;
            amazonS3Config.AuthenticationRegion = string.IsNullOrWhiteSpace(region) ? "us-east-1" : region;
        }
        else if (!string.IsNullOrWhiteSpace(region))
        {
            amazonS3Config.RegionEndpoint = RegionEndpoint.GetBySystemName(region);
        }

        // The SDK trades a service account's token for keys (IRSA) with this client; its own search for the assembly fails inside a plug-in.
        GlobalRuntimeDependencyRegistry.Instance.RegisterSecurityTokenServiceClient(CreateSecurityTokenServiceClient);
        var accessKey = s3BlobsOptions.AccessKey;
        // Without keys the SDK's default chain applies: environment, web identity (IRSA), instance profile.
        var amazonS3Client = string.IsNullOrWhiteSpace(accessKey)
            ? new AmazonS3Client(amazonS3Config)
            : new AmazonS3Client(new BasicAWSCredentials(accessKey, s3BlobsOptions.SecretKey), amazonS3Config);
        var settings = new S3BlobsSettings { Bucket = bucket, KeyPrefix = s3BlobsOptions.KeyPrefix, PartSize = partSizeMiB * 1024 * 1024 };
        return (settings, amazonS3Client);
    }

    private static object CreateSecurityTokenServiceClient(CreateInstanceContext createInstanceContext)
    {
        return new AmazonSecurityTokenServiceClient(new AnonymousAWSCredentials(), createInstanceContext.SecurityTokenServiceClientContextData.Region);
    }
}
