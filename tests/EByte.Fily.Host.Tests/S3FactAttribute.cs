using Amazon.Runtime;
using Amazon.S3;
using Xunit;

namespace EByte.Fily.Host.Tests;

/// <summary>
/// A test that needs an S3-compatible server; it is skipped unless <c>FILY_TEST_S3</c> holds its
/// URL with credentials and bucket, such as <c>http://key:secret@localhost:8333/fily</c>.
/// </summary>
internal sealed class S3FactAttribute : FactAttribute
{
    /// <summary>The environment variable with the server's URL.</summary>
    public const string UrlVariable = "FILY_TEST_S3";

    public S3FactAttribute()
    {
        if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable(UrlVariable)))
        {
            Skip = $"Set {UrlVariable} to the URL of an S3-compatible server, such as http://key:secret@localhost:8333/bucket, to run this test.";
        }
    }

    /// <summary>Creates a client for the server, to look into the bucket or change it behind the store's back.</summary>
    /// <param name="settings">Settings from <see cref="Settings"/>.</param>
    /// <returns>The client; the caller disposes it.</returns>
    public static AmazonS3Client CreateClient(Dictionary<string, string> settings)
    {
        var amazonS3Config = new AmazonS3Config
        {
            ServiceURL = settings["Fily:S3Blobs:ServiceUrl"],
            AuthenticationRegion = "us-east-1",
            ForcePathStyle = true,
            RequestChecksumCalculation = RequestChecksumCalculation.WHEN_REQUIRED,
            ResponseChecksumValidation = ResponseChecksumValidation.WHEN_REQUIRED,
        };
        return new AmazonS3Client(new BasicAWSCredentials(settings["Fily:S3Blobs:AccessKey"], settings["Fily:S3Blobs:SecretKey"]), amazonS3Config);
    }

    /// <summary>Returns the settings of the S3 blob store plug-in, with a key prefix of its own for each test.</summary>
    /// <param name="partSizeMiB">The part size of multipart uploads.</param>
    /// <returns>The settings.</returns>
    public static Dictionary<string, string> Settings(int partSizeMiB)
    {
        var url = new Uri(Environment.GetEnvironmentVariable(UrlVariable)!);
        var userInfo = url.UserInfo.Split(':', 2);
        return new Dictionary<string, string>
        {
            ["Fily:Roles:Fily:BlobStore"] = "EByte.Fily.BlobStore.S3",
            ["Fily:S3Blobs:ServiceUrl"] = url.GetLeftPart(UriPartial.Authority).Replace(url.UserInfo + "@", string.Empty, StringComparison.Ordinal),
            ["Fily:S3Blobs:AccessKey"] = Uri.UnescapeDataString(userInfo[0]),
            ["Fily:S3Blobs:SecretKey"] = Uri.UnescapeDataString(userInfo[^1]),
            ["Fily:S3Blobs:Bucket"] = url.AbsolutePath.Trim('/'),
            ["Fily:S3Blobs:KeyPrefix"] = $"test-{Guid.NewGuid():N}/",
            ["Fily:S3Blobs:PartSizeMiB"] = partSizeMiB.ToString(System.Globalization.CultureInfo.InvariantCulture),
        };
    }
}
