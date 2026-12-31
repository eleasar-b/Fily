using System.Security.Cryptography.X509Certificates;
using Amazon.Runtime;

namespace EByte.Fily.Plugins.S3Blobs;

/// <summary>Creates the SDK's HTTP clients like the SDK itself does, but refuses servers whose certificate is revoked; the SDK has no setting for that.</summary>
internal sealed class RevocationCheckingHttpClientFactory : HttpClientFactory
{
    /// <inheritdoc />
    public override HttpClient CreateHttpClient(IClientConfig clientConfig)
    {
        var socketsHttpHandler = new SocketsHttpHandler { AllowAutoRedirect = clientConfig.AllowAutoRedirect };
        socketsHttpHandler.SslOptions.CertificateRevocationCheckMode = X509RevocationMode.Online;

        // The SDK trusts only the authorities in this file if it is set, but leaves that to the factory if there is one.
        var caBundlePath = Environment.GetEnvironmentVariable("AWS_CA_BUNDLE");
        if (!string.IsNullOrWhiteSpace(caBundlePath))
        {
            var x509ChainPolicy = new X509ChainPolicy { TrustMode = X509ChainTrustMode.CustomRootTrust, RevocationMode = X509RevocationMode.Online };
            x509ChainPolicy.CustomTrustStore.ImportFromPemFile(caBundlePath);
            socketsHttpHandler.SslOptions.CertificateChainPolicy = x509ChainPolicy;
        }

        var httpClient = new HttpClient(socketsHttpHandler);
        if (clientConfig.Timeout is { } timeout)
        {
            httpClient.Timeout = timeout;
        }

        return httpClient;
    }
}
