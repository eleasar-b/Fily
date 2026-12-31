using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using EByte.Fily.Contracts.Problems;
using EByte.Fily.Host.Problems;
using EByte.Fily.Host.Tests.Fakes;
using EByte.Splicer;
using EByte.Splicer.AspNetCore;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Xunit;

namespace EByte.Fily.Host.Tests;

/// <summary>Every failed API request answers with Problem Details and a code, whoever fails: the host, a plug-in or ASP.NET Core.</summary>
public sealed class ProblemTests : IDisposable
{
    private const string ProbeKey = "EByte.Fily.Tests.SettingsProbe";
    private const string ProbePath = "/api/ebyte.fily.tests.settingsprobe";

    private readonly string _pluginDirectory = Directory.CreateTempSubdirectory("fily-tests-").FullName;

    /// <inheritdoc />
    public void Dispose()
    {
        Directory.Delete(_pluginDirectory, recursive: true);
    }

    /// <summary>Answers without a body of their own get a general code; pages outside the API stay as they are.</summary>
    [Fact]
    public async Task EmptyErrorResponsesGetAGeneralCode()
    {
        using var filyTestServer = new FilyTestServer();
        using var httpClient = filyTestServer.CreateClient();
        using var signedOut = filyTestServer.CreateClient();
        signedOut.DefaultRequestHeaders.Add(TestAuthenticationHandler.AnonymousHeader, "1");

        using var unknown = await httpClient.GetAsync("/api/nothing-here");
        using var notAnAdministrator = await httpClient.GetAsync("/api/admin/users");
        using var noSession = await signedOut.GetAsync("/api/me");
        using var notJson = await httpClient.PutAsync($"/api/ebyte.fily.files/{Guid.NewGuid()}/link", new StringContent("x"));
        using var noFile = await httpClient.GetAsync("/apps/ebyte.fily.files/nothing.js");

        await AssertProblemAsync(unknown, 404, "fily.not-found");
        await AssertProblemAsync(notAnAdministrator, 403, "fily.forbidden");
        await AssertProblemAsync(noSession, 401, "fily.sign-in-required");
        await AssertProblemAsync(notJson, 415, "fily.invalid-request");
        Assert.NotEqual("application/problem+json", noFile.Content.Headers.ContentType?.MediaType);
    }

    /// <summary>A refused value names its field, its code and the values in its sentence.</summary>
    [Fact]
    public async Task WrongValuesNameTheirField()
    {
        using var filyTestServer = new FilyTestServer();
        using var admin = TestUsers.CreateClient(filyTestServer, "root", TestUsers.AdminGroup);

        using var emptySearch = await admin.GetAsync("/api/search?q=%20");
        using var noSuchSegment = await admin.GetAsync("/api/admin/users?segment=nobody");

        var searchError = Assert.Single((await AssertProblemAsync(emptySearch, 400, "fily.invalid-input")).GetProperty("errors").EnumerateArray().ToList());
        Assert.Equal(
            ("q", "fily.search-text-length", "Search for 1 to 255 characters.", 255),
            (searchError.GetProperty("field").GetString(), searchError.GetProperty("code").GetString(), searchError.GetProperty("detail").GetString(), searchError.GetProperty("params").GetProperty("max").GetInt32()));
        Assert.Equal(["segment"], await ReadFieldsAsync(noSuchSegment));
    }

    /// <summary>A plug-in's own error, declared or not (then with a warning in the log), its bugs and unreadable bodies arrive in the same shape, with the exception only in development, and it unloads afterwards.</summary>
    /// <param name="environment">The host's environment.</param>
    [Theory]
    [InlineData("Production")]
    [InlineData("Development")]
    public async Task PluginErrorsHaveCodesAndDoNotKeepThePluginLoaded(string environment)
    {
        TestPlugins.CopyTo(_pluginDirectory, TestPlugins.SettingsProbe);
        using var filyTestServer = new FilyTestServer(_pluginDirectory, new Dictionary<string, string> { [HostDefaults.EnvironmentKey] = environment }, fakeMetadataAndLeases: true, fakeBlobs: true) { AllowUndeclaredProblems = true };
        using var httpClient = filyTestServer.CreateClient();

        await AssertPluginErrorsAsync(httpClient, environment == "Development");
        var undeclared = Assert.Single(filyTestServer.UndeclaredProblems);
        Assert.Contains("FailUndeclared", undeclared, StringComparison.Ordinal);
        Assert.Contains("answered with settings-probe.limit-reached, which", undeclared, StringComparison.Ordinal);

        // As in UnloadTests: leave the stack frames of the last request first.
        await Task.Yield();
        var unloadResult = filyTestServer.Services.GetRequiredService<PluginHost>().Unload(ProbeKey);
        Assert.True(unloadResult.WaitForCollection(TimeSpan.FromSeconds(10)), string.Join(Environment.NewLine, unloadResult.DiagnoseLeaks()));
    }

    /// <summary>
    /// The codes of a plug-in's action are compared only if the action has run: Splicer answers 404 itself while the
    /// plug-in unloads, and then leaves the endpoint on the request.
    /// </summary>
    /// <param name="hasRun">Whether the action has run.</param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ChecksOnlyPluginActionsThatHaveRun(bool hasRun)
    {
        var httpContext = new DefaultHttpContext();
        httpContext.SetEndpoint(new Endpoint(null, new EndpointMetadataCollection(new ControllerActionDescriptor(), new PluginEndpointMetadata(ProbeKey)), "Action"));
        var problemDeclarationMiddleware = new ProblemDeclarationMiddleware(c =>
        {
            c.SetEndpoint(hasRun ? null : c.GetEndpoint());
            c.Response.StatusCode = StatusCodes.Status404NotFound;
            return Task.CompletedTask;
        });

        await problemDeclarationMiddleware.InvokeAsync(httpContext);

        Assert.Equal(hasRun ? 1 : 0, httpContext.Items.Count);
    }

    /// <summary>An unexpected error is one log entry with the exception and the client's trace id, without the path: a share link's token must not get into the log.</summary>
    [Fact]
    public async Task LogsUnexpectedErrorsWithTheTraceIdAndWithoutThePath()
    {
        TestPlugins.CopyTo(_pluginDirectory, TestPlugins.SettingsProbe);
        using var errorLog = new ErrorLog();
        using var filyTestServer = new FilyTestServer(_pluginDirectory, new Dictionary<string, string>(), fakeMetadataAndLeases: true, fakeBlobs: true);
        using var withErrorLog = filyTestServer.WithWebHostBuilder(webHostBuilder => webHostBuilder.ConfigureLogging(loggingBuilder => loggingBuilder.AddProvider(errorLog)));
        using var httpClient = withErrorLog.CreateClient();

        using var bug = await httpClient.GetAsync(ProbePath + "/bug");

        var traceId = (await AssertProblemAsync(bug, 500, "fily.unexpected")).GetProperty("traceId").GetString()!;
        var entry = Assert.Single(errorLog.Entries);
        Assert.Contains(traceId, entry, StringComparison.Ordinal);
        Assert.Contains("An internal detail", entry, StringComparison.Ordinal);
        Assert.DoesNotContain(ProbePath, entry, StringComparison.Ordinal);
    }

    /// <summary>A field is named exactly as the client sent it, also when its name is a settings key.</summary>
    [Fact]
    public async Task FieldsKeepTheClientsSpelling()
    {
        TestPlugins.CopyTo(_pluginDirectory, TestPlugins.Settings);
        using var filyTestServer = new FilyTestServer(_pluginDirectory, new Dictionary<string, string>(), fakeMetadataAndLeases: true, fakeBlobs: true);
        using var admin = TestUsers.CreateClient(filyTestServer, "root", TestUsers.AdminGroup);
        using var stringContent = new StringContent("""{"values":{"Fily:Trash:RetentionDays":7}}""", Encoding.UTF8, "application/json");

        using var numberInsteadOfText = await admin.PutAsync("/api/ebyte.fily.settings/Fily:Trash", stringContent);

        Assert.Equal(["values.Fily:Trash:RetentionDays"], await ReadFieldsAsync(numberInsteadOfText));
    }

    /// <summary>Codes are kebab case with an owner, and only error statuses are accepted.</summary>
    /// <param name="code">The code.</param>
    /// <param name="status">The status.</param>
    [Theory]
    [InlineData("name-taken", 409)]
    [InlineData("files.NameTaken", 409)]
    [InlineData("files.name-taken\n", 409)]
    [InlineData("files.name-taken", 200)]
    public void RefusesMalformedProblemTypes(string code, int status)
    {
        Assert.ThrowsAny<ArgumentException>(() => new ProblemType(code, status, "Text."));
    }

    /// <summary>Asserts that a response is Problem Details with a code, its type and a trace id.</summary>
    /// <param name="httpResponseMessage">The response.</param>
    /// <param name="status">The expected status code.</param>
    /// <param name="code">The expected code.</param>
    /// <returns>The body.</returns>
    internal static async Task<JsonElement> AssertProblemAsync(HttpResponseMessage httpResponseMessage, int status, string code)
    {
        Assert.Equal("application/problem+json", httpResponseMessage.Content.Headers.ContentType?.MediaType);
        var problem = await httpResponseMessage.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(
            ((HttpStatusCode)status, status, code, "urn:fily:problem:" + code),
            (httpResponseMessage.StatusCode, problem.GetProperty("status").GetInt32(), problem.GetProperty("code").GetString(), problem.GetProperty("type").GetString()));
        Assert.NotEmpty(problem.GetProperty("traceId").GetString()!);
        return problem;
    }

    private static async Task AssertPluginErrorsAsync(HttpClient httpClient, bool isDevelopment)
    {
        using var expected = await httpClient.GetAsync(ProbePath + "/problem");
        using var undeclared = await httpClient.GetAsync(ProbePath + "/undeclared");
        using var bug = await httpClient.GetAsync(ProbePath + "/bug");
        using var wrongType = await PostJsonAsync(httpClient, """{"limit":"many"}""");
        using var malformed = await PostJsonAsync(httpClient, "{");
        using var empty = await PostJsonAsync(httpClient, "");

        var problem = await AssertProblemAsync(expected, 409, "settings-probe.limit-reached");
        // The value that looks like a placeholder stays as it is.
        Assert.Equal("The {limit} probe allows only 5.", problem.GetProperty("detail").GetString());
        Assert.Equal(5, problem.GetProperty("params").GetProperty("limit").GetInt32());
        await AssertProblemAsync(undeclared, 400, "fily.invalid-input");
        var unexpected = await AssertProblemAsync(bug, 500, "fily.unexpected");
        Assert.Equal("Something went wrong. Try again later.", unexpected.GetProperty("detail").GetString());
        Assert.Equal(isDevelopment, unexpected.GetRawText().Contains("internal detail", StringComparison.Ordinal));
        Assert.Equal(isDevelopment, unexpected.TryGetProperty("exception", out _));
        Assert.Equal(["limit"], await ReadFieldsAsync(wrongType));
        Assert.DoesNotContain("System.", await wrongType.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        await AssertProblemAsync(malformed, 400, "fily.invalid-request");
        await AssertProblemAsync(empty, 400, "fily.invalid-request");
    }

    private static async Task<HttpResponseMessage> PostJsonAsync(HttpClient httpClient, string json)
    {
        using var stringContent = new StringContent(json, Encoding.UTF8, "application/json");
        return await httpClient.PostAsync(ProbePath, stringContent);
    }

    private static async Task<List<string?>> ReadFieldsAsync(HttpResponseMessage httpResponseMessage)
    {
        var problem = await AssertProblemAsync(httpResponseMessage, 400, "fily.invalid-input");
        return problem.GetProperty("errors").EnumerateArray().Select(e => e.GetProperty("field").GetString()).ToList();
    }
}
