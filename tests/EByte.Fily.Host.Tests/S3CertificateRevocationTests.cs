using System.Security.Authentication;
using EByte.Fily.Contracts.Storage;
using EByte.Fily.Host.Tests.Fakes;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace EByte.Fily.Host.Tests;

/// <summary>The S3 blob store plug-in against a server whose certificate cannot be checked for revocation.</summary>
public sealed class S3CertificateRevocationTests : IDisposable
{
    private const string CaBundleVariable = "AWS_CA_BUNDLE";

    private readonly string _workDirectory = Directory.CreateTempSubdirectory("fily-tests-").FullName;
    private readonly string? _caBundle = Environment.GetEnvironmentVariable(CaBundleVariable);

    /// <summary>By default the server is refused, although its authority is trusted; the deployment can turn the check off.</summary>
    [Fact]
    public async Task RefusesACertificateItCannotCheck()
    {
        await using var fakeS3TlsServer = await FakeS3TlsServer.StartAsync();
        var caBundlePath = Path.Combine(_workDirectory, "ca.pem");
        await File.WriteAllTextAsync(caBundlePath, fakeS3TlsServer.AuthorityPem);
        Environment.SetEnvironmentVariable(CaBundleVariable, caBundlePath);
        var pluginDirectory = TestPlugins.CopyTo(Path.Combine(_workDirectory, "plugins"), TestPlugins.S3Blobs);
        var settings = new Dictionary<string, string>
        {
            ["Fily:Roles:Fily:BlobStore"] = "EByte.Fily.BlobStore.S3",
            ["Fily:S3Blobs:ServiceUrl"] = fakeS3TlsServer.Url,
            ["Fily:S3Blobs:Bucket"] = "fily",
            ["Fily:S3Blobs:AccessKey"] = "key",
            ["Fily:S3Blobs:SecretKey"] = "secret",
        };

        await using (var checkingServer = new FilyTestServer(pluginDirectory, settings, fakeMetadataAndLeases: true, fakeBlobs: false))
        {
            var exception = await Assert.ThrowsAnyAsync<Exception>(() => DeleteABlobAsync(checkingServer));
            var authenticationException = Assert.IsType<AuthenticationException>(exception.GetBaseException());
            Assert.Contains("RevocationStatusUnknown", authenticationException.Message, StringComparison.Ordinal);
        }

        settings["Fily:S3Blobs:CheckCertificateRevocation"] = "false";
        await using var trustingServer = new FilyTestServer(pluginDirectory, settings, fakeMetadataAndLeases: true, fakeBlobs: false);
        await DeleteABlobAsync(trustingServer);
    }

    /// <inheritdoc />
    public void Dispose()
    {
        Environment.SetEnvironmentVariable(CaBundleVariable, _caBundle);
        Directory.Delete(_workDirectory, recursive: true);
    }

    private static Task DeleteABlobAsync(FilyTestServer filyTestServer)
    {
        return filyTestServer.Services.GetRequiredService<IBlobStore>().DeleteAsync(Guid.NewGuid().ToString("N"), CancellationToken.None);
    }
}
