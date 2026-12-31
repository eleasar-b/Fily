using System.Security.Authentication;
using EByte.Fily.Contracts.Storage;
using EByte.Fily.Host.Tests.Fakes;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace EByte.Fily.Host.Tests;

/// <summary>
/// The S3 blob store plug-in against servers whose certificate cannot be checked for revocation: they are refused by
/// default, although their authority is trusted, and accepted when the deployment turns the check off.
/// </summary>
public sealed class S3CertificateRevocationTests : IDisposable
{
    private readonly string _workDirectory = Directory.CreateTempSubdirectory("fily-tests-").FullName;
    private readonly Dictionary<string, string?> _oldVariables = [];

    /// <summary>The storage service itself.</summary>
    [Fact]
    public async Task ChecksTheStorageService()
    {
        await using var fakeS3TlsServer = await StartServerAsync();
        var settings = Settings(fakeS3TlsServer);
        settings["Fily:S3Blobs:AccessKey"] = "key";
        settings["Fily:S3Blobs:SecretKey"] = "secret";

        await AssertRefusedAsync(settings);

        settings["Fily:S3Blobs:CheckCertificateRevocation"] = "false";
        await DeleteABlobAsync(settings);
        Assert.Contains("Credential=key/", fakeS3TlsServer.Authorization, StringComparison.Ordinal);
    }

    /// <summary>Without keys the plug-in signs in with the IAM role of its service account, at AWS STS.</summary>
    [Fact]
    public async Task ChecksTheServerThatGivesTheCredentialsOfAnIamRole()
    {
        await using var fakeS3TlsServer = await StartServerAsync();
        var tokenPath = Path.Combine(_workDirectory, "token");
        await File.WriteAllTextAsync(tokenPath, "token");
        SetVariable("AWS_ACCESS_KEY_ID", null);
        SetVariable("AWS_SECRET_ACCESS_KEY", null);
        SetVariable("AWS_REGION", "eu-central-1");
        SetVariable("AWS_ROLE_ARN", "arn:aws:iam::123456789012:role/fily");
        SetVariable("AWS_WEB_IDENTITY_TOKEN_FILE", tokenPath);
        SetVariable("AWS_ENDPOINT_URL_STS", fakeS3TlsServer.Url);
        var settings = Settings(fakeS3TlsServer);

        // Nothing listens there, so only the request for the credentials can fail because of a certificate.
        settings["Fily:S3Blobs:ServiceUrl"] = "http://127.0.0.1:1";
        await AssertRefusedAsync(settings);

        settings["Fily:S3Blobs:ServiceUrl"] = fakeS3TlsServer.Url;
        settings["Fily:S3Blobs:CheckCertificateRevocation"] = "false";
        await DeleteABlobAsync(settings);
        Assert.Contains("Credential=role-key/", fakeS3TlsServer.Authorization, StringComparison.Ordinal);
    }

    /// <inheritdoc />
    public void Dispose()
    {
        foreach (var (name, value) in _oldVariables)
        {
            Environment.SetEnvironmentVariable(name, value);
        }

        Directory.Delete(_workDirectory, recursive: true);
    }

    private static Dictionary<string, string> Settings(FakeS3TlsServer fakeS3TlsServer)
    {
        return new Dictionary<string, string>
        {
            ["Fily:Roles:Fily:BlobStore"] = "EByte.Fily.BlobStore.S3",
            ["Fily:S3Blobs:ServiceUrl"] = fakeS3TlsServer.Url,
            ["Fily:S3Blobs:Bucket"] = "fily",
        };
    }

    private async Task<FakeS3TlsServer> StartServerAsync()
    {
        var fakeS3TlsServer = await FakeS3TlsServer.StartAsync();
        var caBundlePath = Path.Combine(_workDirectory, "ca.pem");
        await File.WriteAllTextAsync(caBundlePath, fakeS3TlsServer.AuthorityPem);
        SetVariable("AWS_CA_BUNDLE", caBundlePath);
        return fakeS3TlsServer;
    }

    private async Task AssertRefusedAsync(Dictionary<string, string> settings)
    {
        var exception = await Assert.ThrowsAnyAsync<Exception>(() => DeleteABlobAsync(settings));
        var authenticationException = Assert.IsType<AuthenticationException>(exception.GetBaseException());
        Assert.Contains("RevocationStatusUnknown", authenticationException.Message, StringComparison.Ordinal);
    }

    private async Task DeleteABlobAsync(Dictionary<string, string> settings)
    {
        var pluginDirectory = TestPlugins.CopyTo(Directory.CreateDirectory(Path.Combine(_workDirectory, Guid.NewGuid().ToString("N"))).FullName, TestPlugins.S3Blobs);
        await using var filyTestServer = new FilyTestServer(pluginDirectory, settings, fakeMetadataAndLeases: true, fakeBlobs: false);
        await filyTestServer.Services.GetRequiredService<IBlobStore>().DeleteAsync(Guid.NewGuid().ToString("N"), CancellationToken.None);
    }

    private void SetVariable(string name, string? value)
    {
        _oldVariables.TryAdd(name, Environment.GetEnvironmentVariable(name));
        Environment.SetEnvironmentVariable(name, value);
    }
}
