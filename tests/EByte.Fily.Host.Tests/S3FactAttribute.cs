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

    /// <summary>Returns the settings of the S3 blob store plug-in, with a key prefix of its own for each test.</summary>
    /// <param name="partSizeMiB">The part size of multipart uploads.</param>
    /// <returns>The settings.</returns>
    public static Dictionary<string, string> Settings(int partSizeMiB)
    {
        var url = new Uri(Environment.GetEnvironmentVariable(UrlVariable)!);
        var userInfo = url.UserInfo.Split(':', 2);
        return new Dictionary<string, string>
        {
            ["Fily:BlobStore"] = "Fily.S3Blobs",
            ["Fily:S3Blobs:ServiceUrl"] = url.GetLeftPart(UriPartial.Authority).Replace(url.UserInfo + "@", string.Empty, StringComparison.Ordinal),
            ["Fily:S3Blobs:AccessKey"] = Uri.UnescapeDataString(userInfo[0]),
            ["Fily:S3Blobs:SecretKey"] = Uri.UnescapeDataString(userInfo[^1]),
            ["Fily:S3Blobs:Bucket"] = url.AbsolutePath.Trim('/'),
            ["Fily:S3Blobs:KeyPrefix"] = $"test-{Guid.NewGuid():N}/",
            ["Fily:S3Blobs:PartSizeMiB"] = partSizeMiB.ToString(System.Globalization.CultureInfo.InvariantCulture),
        };
    }
}
