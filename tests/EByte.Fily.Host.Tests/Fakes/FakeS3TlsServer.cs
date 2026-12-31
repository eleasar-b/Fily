using System.Net;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;

namespace EByte.Fily.Host.Tests.Fakes;

/// <summary>
/// An HTTPS server on a free local port that is both S3 with an empty bucket and AWS STS, which trades a service account's token
/// for the access key <c>role-key</c>. A certificate authority of its own signed its certificate, which names no revocation list, so nobody can tell whether it is revoked.
/// </summary>
internal sealed class FakeS3TlsServer : IAsyncDisposable
{
    private readonly WebApplication _webApplication;

    private FakeS3TlsServer(WebApplication webApplication, string authorityPem)
    {
        _webApplication = webApplication;
        _webApplication.Run(AnswerAsync);
        AuthorityPem = authorityPem;
    }

    /// <summary>Gets the authorization header of the last request to S3.</summary>
    public string? Authorization { get; private set; }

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
        var fakeS3TlsServer = new FakeS3TlsServer(webApplication, authorityCertificate.ExportCertificatePem());
        await webApplication.StartAsync();
        return fakeS3TlsServer;
    }

    /// <inheritdoc />
    public ValueTask DisposeAsync()
    {
        return _webApplication.DisposeAsync();
    }

    private Task AnswerAsync(HttpContext httpContext)
    {
        if (httpContext.Request.Method != HttpMethods.Post)
        {
            Authorization = httpContext.Request.Headers.Authorization;
            return httpContext.Response.WriteAsync("<ListBucketResult/>");
        }

        return httpContext.Response.WriteAsync($"""
            <AssumeRoleWithWebIdentityResponse xmlns="https://sts.amazonaws.com/doc/2011-06-15/">
              <AssumeRoleWithWebIdentityResult>
                <Credentials>
                  <AccessKeyId>role-key</AccessKeyId>
                  <SecretAccessKey>role-secret</SecretAccessKey>
                  <SessionToken>role-session</SessionToken>
                  <Expiration>{DateTime.UtcNow.AddHours(1):yyyy-MM-ddTHH:mm:ssZ}</Expiration>
                </Credentials>
              </AssumeRoleWithWebIdentityResult>
            </AssumeRoleWithWebIdentityResponse>
            """);
    }
}
