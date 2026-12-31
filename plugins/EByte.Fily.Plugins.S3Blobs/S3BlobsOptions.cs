using System.ComponentModel.DataAnnotations;
using EByte.Fily.Contracts.Settings;

namespace EByte.Fily.Plugins.S3Blobs;

/// <summary>
/// The plug-in's settings, below <c>Fily:S3Blobs</c>. Only the deployment sets them: a wrong bucket,
/// prefix or key on the settings page would hide every file.
/// </summary>
[Settings(S3BlobsSettings.Section, Title = "S3 blob storage")]
public sealed class S3BlobsOptions
{
    /// <summary>Gets or sets the address of an S3-compatible service; empty for Amazon S3.</summary>
    [Setting("Service URL", Description = "Address of the S3-compatible service. Empty for Amazon S3.")]
    [Bootstrap]
    public string ServiceUrl { get; set; } = "";

    /// <summary>Gets or sets the region of the bucket.</summary>
    [Setting("Region", Description = "Region of the bucket.")]
    [Bootstrap]
    public string Region { get; set; } = "";

    /// <summary>Gets or sets the bucket that holds the blobs; it must exist.</summary>
    [Setting("Bucket", Description = "The bucket that holds the files.")]
    [Bootstrap]
    public string Bucket { get; set; } = "";

    /// <summary>Gets or sets the prefix of every object key, such as <c>fily/</c>.</summary>
    [Setting("Key prefix", Description = "Prefix of every object key. Changing it hides existing files.")]
    [Bootstrap]
    public string KeyPrefix { get; set; } = "";

    /// <summary>Gets or sets the access key ID; empty for the SDK's default credentials (IRSA, instance profile).</summary>
    [Setting("Access key", Description = "ID of the access key Fily signs in with. Empty for the default credentials of the environment.")]
    [Bootstrap]
    public string AccessKey { get; set; } = "";

    /// <summary>Gets or sets the secret of the access key.</summary>
    [Setting("Secret key")]
    [Secret]
    [Bootstrap]
    public string SecretKey { get; set; } = "";

    /// <summary>Gets or sets the size of the parts of a multipart upload in MiB.</summary>
    [Setting("Part size (MiB)", Description = "Size of each part of a multipart upload. Each upload request holds one part in memory. 5 to 512.")]
    [Range(S3BlobsSettings.MinimumPartSizeMiB, S3BlobsSettings.MaximumPartSizeMiB)]
    [Bootstrap]
    public int PartSizeMiB { get; set; } = 16;

    /// <summary>Gets or sets whether buckets go in the path instead of the host name; empty for on with a service URL.</summary>
    [Setting("Path-style addressing", Description = "Bucket in the path, not the host name. On by default with a service URL.")]
    [Bootstrap]
    public bool? ForcePathStyle { get; set; }

    /// <summary>Gets or sets a value indicating whether a storage service with a revoked certificate is refused.</summary>
    [Setting("Check for revoked certificates", Description = "Refuses the storage service if its certificate is revoked, or if the certificate authority cannot be asked. Turn off only if your certificate authority publishes no revocation list.")]
    [Bootstrap]
    public bool CheckCertificateRevocation { get; set; } = true;
}
