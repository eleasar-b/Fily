using EByte.Fily.Contracts.Coordination;
using EByte.Fily.Contracts.Data.Provider;
using EByte.Fily.Contracts.DataProtection;
using EByte.Fily.Contracts.Identity;
using EByte.Fily.Contracts.Messaging;
using EByte.Fily.Contracts.Metadata;
using EByte.Fily.Contracts.Plugins;
using EByte.Fily.Contracts.Settings;
using EByte.Fily.Contracts.Storage;
using EByte.Fily.Host.Roles;
using EByte.Fily.Host.Tests.Fakes;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.DataProtection.Repositories;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xunit;

namespace EByte.Fily.Host.Tests;

/// <summary>
/// A test server, by default with the files plug-in and fake stores in memory. Requests are signed in
/// as a test user unless they carry <see cref="TestAuthenticationHandler.AnonymousHeader"/>.
/// </summary>
internal sealed class FilyTestServer : WebApplicationFactory<Program>
{
    /// <summary>The key encryption key test servers use unless the settings give another.</summary>
    public const string KeyEncryptionKey = "dGVzdC1rZXktZW5jcnlwdGlvbi1rZXktMzItYnl0ZXM=";

    private readonly string? _ownedDirectory;
    private readonly string _pluginDirectory;
    private readonly IReadOnlyDictionary<string, string> _settings;
    private readonly bool _fakeMetadataAndLeases;
    private readonly bool _fakeBlobs;
    private readonly ErrorLog _warningLog = new(LogLevel.Warning);

    /// <summary>Creates a server with the files plug-in whose stores are all fakes.</summary>
    public FilyTestServer()
        : this(Directory.CreateTempSubdirectory("fily-tests-").FullName)
    {
    }

    private FilyTestServer(string ownedDirectory, params string[] pluginNames)
        : this(TestPlugins.CopyTo(ownedDirectory, [TestPlugins.Files, .. pluginNames]), new Dictionary<string, string>(), true, true)
    {
        _ownedDirectory = ownedDirectory;
    }

    /// <summary>Creates a server with the files plug-in and other plug-ins, whose stores are all fakes.</summary>
    /// <param name="pluginNames">The other plug-ins, as in <see cref="TestPlugins"/>.</param>
    /// <returns>The server.</returns>
    public static FilyTestServer WithPlugins(params string[] pluginNames)
    {
        return new FilyTestServer(Directory.CreateTempSubdirectory("fily-tests-").FullName, pluginNames);
    }

    /// <summary>Creates a server that loads plug-ins.</summary>
    /// <param name="pluginDirectory">The folder to load plug-ins from.</param>
    /// <param name="settings">Configuration settings for the plug-ins.</param>
    /// <param name="fakeMetadataAndLeases">Whether to use fakes for the metadata and user stores, the leases, the event bus and the Data Protection keys instead of a plug-in.</param>
    /// <param name="fakeBlobs">Whether to use a fake blob store instead of a plug-in.</param>
    public FilyTestServer(string pluginDirectory, IReadOnlyDictionary<string, string> settings, bool fakeMetadataAndLeases, bool fakeBlobs)
    {
        _pluginDirectory = pluginDirectory;
        _settings = settings;
        _fakeMetadataAndLeases = fakeMetadataAndLeases;
        _fakeBlobs = fakeBlobs;
    }

    /// <summary>Gets the fake metadata store, so a test can make it fail.</summary>
    public InMemoryMetadataStore MetadataStore { get; } = new();

    /// <summary>Gets the fake user store.</summary>
    public InMemoryUserStore UserStore { get; } = new();

    /// <summary>Gets the fake blob store, so a test can step in while it writes.</summary>
    public InMemoryBlobStore BlobStore { get; } = new();

    /// <summary>Gets the fake store of the Data Protection keys; give two servers the same one to share keys.</summary>
    public InMemoryXmlRepository XmlRepository { get; init; } = new();

    /// <summary>Gets the fake lease provider, so a test can hold a lease.</summary>
    public InMemoryLeaseProvider LeaseProvider { get; } = new();

    /// <summary>Gets the fake event bus, used with the fake metadata store; give two servers the same one to connect them.</summary>
    public InMemoryEventBus EventBus { get; init; } = new();

    /// <summary>Gets the fake store of every plug-in's own data, used with the fake metadata store; give two servers the same one to share it.</summary>
    public InMemoryPluginDataProvider PluginDataProvider { get; init; } = new();

    /// <summary>Gets the fake store of the plug-ins page's states, used with the fake metadata store; give two servers the same one to share them.</summary>
    public InMemoryPluginStateStore PluginStateStore { get; init; } = new();

    /// <summary>Gets a value indicating whether the fake sign-in provider is used instead of a plug-in; default <see langword="true"/>.</summary>
    public bool FakeSignIn { get; init; } = true;

    /// <summary>Gets the fake sign-in provider, used unless <see cref="FakeSignIn"/> is <see langword="false"/>.</summary>
    public FakeSignInProvider SignInProvider { get; } = new();

    /// <summary>Gets the quota of accounts without their own; <see langword="null"/> for no limit.</summary>
    public long? DefaultQuotaBytes { get; init; }

    /// <summary>Gets more configuration settings for the host, on top of those given to the constructor.</summary>
    public IReadOnlyDictionary<string, string> ExtraSettings { get; init; } = new Dictionary<string, string>();

    /// <summary>Gets or sets the clock the host uses, if it is not the system clock; set it before the first request.</summary>
    public TimeProvider? TimeProvider { get; set; }

    /// <summary>Gets the warnings about answers with codes the action does not declare; one fails the test when the server is disposed.</summary>
    public IEnumerable<string> UndeclaredProblems => _warningLog.Entries.Where(e => e.Contains("which it does not declare", StringComparison.Ordinal));

    /// <summary>Gets a value indicating whether the test expects <see cref="UndeclaredProblems"/>.</summary>
    public bool AllowUndeclaredProblems { get; init; }

    /// <inheritdoc />
    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        if (_ownedDirectory is not null)
        {
            Directory.Delete(_ownedDirectory, recursive: true);
        }

        Assert.True(AllowUndeclaredProblems || !UndeclaredProblems.Any(), string.Join(Environment.NewLine, UndeclaredProblems));
    }

    /// <inheritdoc />
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("Fily:PluginDirectory", _pluginDirectory);
        builder.UseSetting("Fily:DataProtection:KeyEncryptionKey", KeyEncryptionKey);
        builder.UseSetting("Fily:DataProtection:KeyEncryptionKeyFile", "");
        if (_fakeBlobs)
        {
            // The fake replaces the blob store plug-in, so the default choice in appsettings.json names none that is installed.
            builder.UseSetting("Fily:Roles:Fily:BlobStore", "");
        }

        foreach (var (key, value) in _settings.Concat(ExtraSettings))
        {
            builder.UseSetting(key, value);
        }

        if (DefaultQuotaBytes is not null)
        {
            builder.UseSetting("Fily:Users:DefaultQuota", DefaultQuotaBytes.Value.ToString(System.Globalization.CultureInfo.InvariantCulture));
        }

        builder.ConfigureLogging(loggingBuilder => loggingBuilder.AddProvider(_warningLog));
        builder.ConfigureTestServices(services =>
        {
            services.AddSingleton(new InfrastructureOverrides()
                .Set<IMetadataStore>(_fakeMetadataAndLeases ? MetadataStore : null)
                .Set<IUserStore>(_fakeMetadataAndLeases ? UserStore : null)
                .Set<ILeaseProvider>(_fakeMetadataAndLeases ? LeaseProvider : null)
                .Set<IDataProtectionKeyStore>(_fakeMetadataAndLeases ? XmlRepository : null)
                .Set<IEventBus>(_fakeMetadataAndLeases ? EventBus : null)
                .Set<IPluginStateStore>(_fakeMetadataAndLeases ? PluginStateStore : null)
                .Set<IPluginDataProvider>(_fakeMetadataAndLeases ? PluginDataProvider : null)
                .Set<IBlobStore>(_fakeBlobs ? BlobStore : null));

            if (FakeSignIn)
            {
                services.AddSingleton<ISignInProvider>(SignInProvider);
            }

            if (TimeProvider is not null)
            {
                services.AddSingleton(TimeProvider);
            }

            services.AddAuthentication().AddScheme<AuthenticationSchemeOptions, TestAuthenticationHandler>(TestAuthenticationHandler.SchemeName, null);
            services.PostConfigure<AuthenticationOptions>(authenticationOptions => authenticationOptions.DefaultAuthenticateScheme = TestAuthenticationHandler.SchemeName);
        });
    }
}
