using System.Net;
using Xunit;

namespace EByte.Fily.Host.Tests;

/// <summary>Tests of the Kubernetes probe endpoints.</summary>
public sealed class HealthCheckTests : IDisposable
{
    private readonly FilyTestServer _filyTestServer = new();

    /// <summary>Both probes answer 200 when the stores are there.</summary>
    /// <param name="path">The probe's path.</param>
    [Theory]
    [InlineData("/healthz/live")]
    [InlineData("/healthz/ready")]
    public async Task ProbeIsHealthy(string path)
    {
        using var httpClient = _filyTestServer.CreateClient();

        using var httpResponseMessage = await httpClient.GetAsync(path);

        Assert.Equal(HttpStatusCode.OK, httpResponseMessage.StatusCode);
        Assert.Equal("Healthy", await httpResponseMessage.Content.ReadAsStringAsync());
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _filyTestServer.Dispose();
    }
}
