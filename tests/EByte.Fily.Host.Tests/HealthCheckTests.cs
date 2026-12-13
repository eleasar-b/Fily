using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace EByte.Fily.Host.Tests;

/// <summary>Tests of the Kubernetes probe endpoints.</summary>
public sealed class HealthCheckTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _webApplicationFactory;

    /// <summary>Creates the tests with a shared test server.</summary>
    /// <param name="webApplicationFactory">The factory for the test server.</param>
    public HealthCheckTests(WebApplicationFactory<Program> webApplicationFactory)
    {
        _webApplicationFactory = webApplicationFactory.WithWebHostBuilder(webHostBuilder =>
        {
            // A folder that does not exist: the host must start without plug-ins.
            webHostBuilder.UseSetting("Fily:PluginDirectory", Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N")));
        });
    }

    /// <summary>Both probes answer 200 when no plug-in is installed.</summary>
    /// <param name="path">The probe's path.</param>
    [Theory]
    [InlineData("/healthz/live")]
    [InlineData("/healthz/ready")]
    public async Task ProbeIsHealthyWithoutPlugins(string path)
    {
        using var httpClient = _webApplicationFactory.CreateClient();

        using var httpResponseMessage = await httpClient.GetAsync(path);

        Assert.Equal(HttpStatusCode.OK, httpResponseMessage.StatusCode);
        Assert.Equal("Healthy", await httpResponseMessage.Content.ReadAsStringAsync());
    }
}
