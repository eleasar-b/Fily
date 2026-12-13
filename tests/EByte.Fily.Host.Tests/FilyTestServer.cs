using EByte.Fily.Contracts.Coordination;
using EByte.Fily.Contracts.Metadata;
using EByte.Fily.Contracts.Storage;
using EByte.Fily.Host.Tests.Fakes;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace EByte.Fily.Host.Tests;

/// <summary>A test server, by default with the files plug-in and fake stores in memory.</summary>
internal sealed class FilyTestServer : WebApplicationFactory<Program>
{
    private readonly string? _ownedDirectory;
    private readonly string _pluginDirectory;
    private readonly IReadOnlyDictionary<string, string> _settings;
    private readonly bool _fakeMetadataAndLeases;
    private readonly bool _fakeBlobs;

    /// <summary>Creates a server with the files plug-in whose stores are all fakes.</summary>
    public FilyTestServer()
        : this(Directory.CreateTempSubdirectory("fily-tests-").FullName)
    {
    }

    private FilyTestServer(string ownedDirectory)
        : this(TestPlugins.CopyTo(ownedDirectory, TestPlugins.Files), new Dictionary<string, string>(), true, true)
    {
        _ownedDirectory = ownedDirectory;
    }

    /// <summary>Creates a server that loads plug-ins.</summary>
    /// <param name="pluginDirectory">The folder to load plug-ins from.</param>
    /// <param name="settings">Configuration settings for the plug-ins.</param>
    /// <param name="fakeMetadataAndLeases">Whether to use fakes for the metadata store and the leases instead of a plug-in.</param>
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

    /// <summary>Gets the fake blob store, so a test can step in while it writes.</summary>
    public InMemoryBlobStore BlobStore { get; } = new();

    /// <summary>Gets the fake lease provider, so a test can hold a lease.</summary>
    public InMemoryLeaseProvider LeaseProvider { get; } = new();

    /// <inheritdoc />
    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        if (_ownedDirectory is not null)
        {
            Directory.Delete(_ownedDirectory, recursive: true);
        }
    }

    /// <inheritdoc />
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("Fily:PluginDirectory", _pluginDirectory);
        foreach (var (key, value) in _settings)
        {
            builder.UseSetting(key, value);
        }

        builder.ConfigureTestServices(services =>
        {
            if (_fakeMetadataAndLeases)
            {
                services.AddSingleton<IMetadataStore>(MetadataStore);
                services.AddSingleton<ILeaseProvider>(LeaseProvider);
            }

            if (_fakeBlobs)
            {
                services.AddSingleton<IBlobStore>(BlobStore);
            }
        });
    }
}
