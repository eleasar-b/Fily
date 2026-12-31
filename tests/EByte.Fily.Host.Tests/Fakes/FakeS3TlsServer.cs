using System.Net;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;

namespace EByte.Fily.Host.Tests.Fakes;

/// <summary>
/// An HTTPS server on a free local port that answers every request with an empty object list. A certificate authority of its own
/// signed its certificate, which names no revocation list, so nobody can tell whether it is revoked.
/// </summary>
internal sealed class FakeS3TlsServer : IAsyncDisposable
{
    private readonly WebApplication _webApplication;

    private FakeS3TlsServer(WebApplication webApplication, string authorityPem)
    {
        _webApplication = webApplication;
        AuthorityPem = authorityPem;
    }

    /// <summary>Gets the certificate of the authority as PEM.</summary>
    public string AuthorityPem { get; }

    /// <summary>Gets the server's address.</summary>
    public string Url => $"https://localhost:{new Uri(_webApplication.Urls.Single()).Port}";

    /// <summary>Starts a server.</summary>
    /// <returns>The running server.</returns>
    public static async Task<FakeS3TlsServer> StartAsync()
    {
        var notBefore = DateTimeOffset.UtcNow.AddDays(-1);
        var notAfter = DateTimeOffset.UtcNow.AddDays(1);
        using var authorityKey = RSA.Create(2048);
        var authorityRequest = new CertificateRequest("CN=Test authority", authorityKey, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        authorityRequest.CertificateExtensions.Add(new X509BasicConstraintsExtension(true, false, 0, true));
        using var authorityCertificate = authorityRequest.CreateSelfSigned(notBefore, notAfter);

        using var serverKey = RSA.Create(2048);
        var serverRequest = new CertificateRequest("CN=localhost", serverKey, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        var subjectAlternativeNameBuilder = new SubjectAlternativeNameBuilder();
        subjectAlternativeNameBuilder.AddDnsName("localhost");
        serverRequest.CertificateExtensions.Add(subjectAlternativeNameBuilder.Build());
        using var publicCertificate = serverRequest.Create(authorityCertificate, notBefore, notAfter, [1]);
        var serverCertificate = publicCertificate.CopyWithPrivateKey(serverKey);

        var webApplicationBuilder = WebApplication.CreateSlimBuilder();
        webApplicationBuilder.WebHost.UseKestrelHttpsConfiguration();
        webApplicationBuilder.WebHost.ConfigureKestrel(k => k.Listen(IPAddress.Loopback, 0, l => l.UseHttps(serverCertificate)));
        var webApplication = webApplicationBuilder.Build();
        webApplication.Run(AnswerAsync);
        await webApplication.StartAsync();
        return new FakeS3TlsServer(webApplication, authorityCertificate.ExportCertificatePem());
    }

    /// <inheritdoc />
    public ValueTask DisposeAsync()
    {
        return _webApplication.DisposeAsync();
    }

    private static Task AnswerAsync(HttpContext httpContext)
    {
        return httpContext.Response.WriteAsync("<ListBucketResult/>");
    }
}
