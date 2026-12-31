using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using EByte.Fily.Contracts.Mail;
using EByte.Fily.Contracts.Problems;
using EByte.Fily.Host.Tests.Fakes;
using EByte.Splicer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xunit;

namespace EByte.Fily.Host.Tests;

/// <summary>The SMTP plug-in: when mail is ready, what reaches the mail server, the test mail, and that it can be unloaded.</summary>
public sealed class SmtpTests : IDisposable
{
    private const string TestMailPath = "/api/ebyte.fily.mail.smtp/mail/test";

    private readonly string _workDirectory = Directory.CreateTempSubdirectory("fily-tests-").FullName;

    /// <summary>Settings saved on the page work at once: the test mail goes to the administrator, and the plug-in unloads afterwards.</summary>
    [Fact]
    public async Task SendsATestMailWithTheSavedSettings()
    {
        await using var fakeSmtpServer = new FakeSmtpServer();
        await using var filyTestServer = CreateServer();
        using var admin = CreateAdmin(filyTestServer);
        Assert.False(IsReady(filyTestServer));
        using (var tooEarly = await admin.PostAsync(TestMailPath, null))
        {
            await ProblemTests.AssertProblemAsync(tooEarly, 503, "fily.mail-not-ready");
        }

        await SaveAsync(admin, HttpStatusCode.NoContent, new()
        {
            ["Fily:Smtp:Host"] = "127.0.0.1",
            ["Fily:Smtp:Port"] = $"{fakeSmtpServer.Port}",
            ["Fily:Smtp:Encryption"] = "None",
            ["Fily:Smtp:RequiresSignIn"] = "true",
            ["Fily:Smtp:UserName"] = "fily",
            ["Fily:Smtp:Password"] = "s3cret",
            ["Fily:Smtp:SenderAddress"] = "cloud@example.org",
        });

        Assert.True(IsReady(filyTestServer));
        using (var sent = await admin.PostAsync(TestMailPath, null))
        {
            Assert.Equal(HttpStatusCode.OK, sent.StatusCode);
            Assert.Equal("Test mail sent to ada@example.com", (await sent.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("message").GetString());
        }

        var lines = fakeSmtpServer.Lines.ToList();
        Assert.Contains(lines, l => l.StartsWith("MAIL FROM:<cloud@example.org>", StringComparison.Ordinal));
        Assert.Contains(lines, l => l.StartsWith("RCPT TO:<ada@example.com>", StringComparison.Ordinal));
        Assert.Equal("QUIT", lines[^1]);
        Assert.Contains("From: Fily <cloud@example.org>", lines);
        Assert.Contains("Subject: Test mail from Fily", lines);
        Assert.Contains("Auto-Submitted: auto-generated", lines);
        Assert.Contains(lines, l => l.StartsWith("Message-", StringComparison.OrdinalIgnoreCase) && l.EndsWith("@example.org>", StringComparison.Ordinal));

        await Task.Yield();
        var unloadResult = filyTestServer.Services.GetRequiredService<PluginHost>().Unload("EByte.Fily.Mail.Smtp");
        Assert.True(unloadResult.WaitForCollection(TimeSpan.FromSeconds(10)), string.Join(Environment.NewLine, unloadResult.DiagnoseLeaks()));
    }

    /// <summary>What the mail server or the connection refuses arrives with its reason, and STARTTLS never falls back to plain text.</summary>
    /// <param name="encryption">The encryption.</param>
    /// <param name="password">The password.</param>
    /// <param name="recipient">The recipient.</param>
    /// <param name="reason">A part of the expected reason.</param>
    [Theory]
    [InlineData("None", "wrong", "bob@example.com", "wrong user name or password")]
    [InlineData("None", "s3cret", FakeSmtpServer.UnknownRecipient, "no such mailbox")]
    [InlineData("StartTls", "s3cret", "bob@example.com", "STARTTLS")]
    public async Task SaysWhyAMailWasNotSent(string encryption, string password, string recipient, string reason)
    {
        await using var fakeSmtpServer = new FakeSmtpServer();
        await using var filyTestServer = CreateServer(new()
        {
            ["Fily:Smtp:Host"] = "127.0.0.1",
            ["Fily:Smtp:Port"] = $"{fakeSmtpServer.Port}",
            ["Fily:Smtp:Encryption"] = encryption,
            ["Fily:Smtp:RequiresSignIn"] = "true",
            ["Fily:Smtp:UserName"] = "fily",
            ["Fily:Smtp:Password"] = password,
            ["Fily:Smtp:SenderAddress"] = "cloud@example.org",
        });
        var mailSender = filyTestServer.Services.GetRequiredService<PluginHost>().GetService<IMailSender>()!;

        var problemException = await Assert.ThrowsAsync<ProblemException>(() => mailSender.SendAsync(new Mail(recipient, null, "Hello", "Text"), CancellationToken.None));

        Assert.Same(FilyProblems.MailNotSent, problemException.Type);
        Assert.Contains(reason, problemException.Message, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("DATA", fakeSmtpServer.Lines);
        Assert.Equal(encryption == "None", fakeSmtpServer.Lines.Any(l => l.StartsWith("AUTH", StringComparison.Ordinal)));
    }

    /// <summary>With a server the settings must be complete, each problem below its field; without one they can always be saved.</summary>
    [Fact]
    public async Task ChecksTheSettings()
    {
        await using var filyTestServer = CreateServer();
        using var admin = CreateAdmin(filyTestServer);

        var problem = await SaveAsync(admin, HttpStatusCode.BadRequest, new() { ["Fily:Smtp:Host"] = "smtp.example.com:587", ["Fily:Smtp:RequiresSignIn"] = "true", ["Fily:Smtp:SenderAddress"] = "Fily <cloud@example.org>" });
        await SaveAsync(admin, HttpStatusCode.NoContent, new() { ["Fily:Smtp:Host"] = "", ["Fily:Smtp:RequiresSignIn"] = "true" });

        Assert.Equal(
            ["Fily:Smtp:Host", "Fily:Smtp:SenderAddress", "Fily:Smtp:UserName", "Fily:Smtp:Password"],
            JsonDocument.Parse(problem).RootElement.GetProperty("errors").EnumerateArray().Select(e => e.GetProperty("field").GetString()));
        Assert.False(IsReady(filyTestServer));
        var sections = await admin.GetFromJsonAsync<JsonElement>("/api/ebyte.fily.settings");
        var section = sections.EnumerateArray().Single(s => s.GetProperty("section").GetString() == "Fily:Smtp");
        Assert.Equal("true", section.GetProperty("settings").EnumerateArray().Single(f => f.GetProperty("key").GetString() == "Fily:Smtp:CheckCertificateRevocation").GetProperty("defaultValue").GetString());
        Assert.Equal(TestMailPath, section.GetProperty("action").GetProperty("path").GetString());
    }

    /// <summary>Wrong values of the deployment, which the settings page never checks, keep mail switched off and are named in the log.</summary>
    /// <param name="host">The server.</param>
    /// <param name="port">The port.</param>
    /// <param name="key">The setting the log names.</param>
    [Theory]
    [InlineData("smtp.example.com", "70000", "Fily:Smtp:Port")]
    [InlineData("smtp.example.com:587", "587", "Fily:Smtp:Host")]
    [InlineData("[::1]", "587", "Fily:Smtp:Host")]
    public async Task NamesWrongValuesOfTheDeployment(string host, string port, string key)
    {
        using var warningLog = new ErrorLog(LogLevel.Warning);
        await using var filyTestServer = CreateServer(new() { ["Fily:Smtp:Host"] = host, ["Fily:Smtp:Port"] = port, ["Fily:Smtp:SenderAddress"] = "cloud@example.org" });
        await using var withWarningLog = filyTestServer.WithWebHostBuilder(webHostBuilder => webHostBuilder.ConfigureLogging(loggingBuilder => loggingBuilder.AddProvider(warningLog)));

        Assert.False(withWarningLog.Services.GetRequiredService<PluginHost>().GetService<IMailSender>()!.IsReady);
        Assert.Single(warningLog.Entries, e => e.Contains($"because {key} is not valid", StringComparison.Ordinal));
    }

    /// <summary>Only administrators send test mails, and only to an address they have.</summary>
    [Fact]
    public async Task RefusesATestMail()
    {
        await using var filyTestServer = CreateServer();
        using var user = filyTestServer.CreateClient();
        using var adminWithoutEmail = TestUsers.CreateClient(filyTestServer, "root", TestUsers.AdminGroup);

        using var forbidden = await user.PostAsync(TestMailPath, null);
        using var noEmailAddress = await adminWithoutEmail.PostAsync(TestMailPath, null);

        await ProblemTests.AssertProblemAsync(forbidden, 403, "fily.forbidden");
        await ProblemTests.AssertProblemAsync(noEmailAddress, 409, "smtp.no-email-address");
    }

    /// <inheritdoc />
    public void Dispose()
    {
        Directory.Delete(_workDirectory, recursive: true);
    }

    // Ada, who has an email address, as an administrator.
    private static HttpClient CreateAdmin(FilyTestServer filyTestServer)
    {
        var httpClient = filyTestServer.CreateClient();
        httpClient.DefaultRequestHeaders.Add(TestAuthenticationHandler.GroupsHeader, TestUsers.AdminGroup);
        return httpClient;
    }

    private static bool IsReady(FilyTestServer filyTestServer)
    {
        return filyTestServer.Services.GetRequiredService<PluginHost>().GetService<IMailSender>()!.IsReady;
    }

    private static async Task<string> SaveAsync(HttpClient admin, HttpStatusCode expected, Dictionary<string, string?> values)
    {
        using var httpResponseMessage = await admin.PutAsJsonAsync("/api/ebyte.fily.settings/Fily:Smtp", new { values });
        var body = await httpResponseMessage.Content.ReadAsStringAsync();
        Assert.True(httpResponseMessage.StatusCode == expected, body);
        return body;
    }

    private FilyTestServer CreateServer(Dictionary<string, string>? settings = null)
    {
        var pluginDirectory = TestPlugins.CopyTo(Path.Combine(_workDirectory, "plugins"), TestPlugins.Settings, TestPlugins.Smtp);
        return new FilyTestServer(pluginDirectory, settings ?? [], fakeMetadataAndLeases: true, fakeBlobs: true);
    }
}
