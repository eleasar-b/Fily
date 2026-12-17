using EByte.Fily.Contracts;
using EByte.Fily.Contracts.Coordination;
using EByte.Fily.Contracts.Data;
using EByte.Fily.Contracts.Data.Provider;
using EByte.Fily.Contracts.Identity;
using EByte.Fily.Contracts.Messaging;
using EByte.Fily.Contracts.Metadata;
using EByte.Fily.Contracts.Plugins;
using EByte.Fily.Contracts.Settings;
using EByte.Fily.Contracts.Storage;
using EByte.Fily.Contracts.Uploads;
using EByte.Fily.Host.Data;
using EByte.Fily.Host.Messaging;
using EByte.Splicer;
using Microsoft.AspNetCore.DataProtection.Repositories;

namespace EByte.Fily.Host.Hosting;

/// <summary>
/// Gives access to the stores that plug-ins provide. The infrastructure stores (metadata, users,
/// blobs, leases, event bus, Data Protection keys, settings, plug-in data) are checked and bound once, after the
/// infrastructure plug-ins have loaded; those plug-ins are never unloaded, so keeping them is safe.
/// Services of feature plug-ins, which can be unloaded, are looked up on every call. A service
/// registered in the host's own container wins, which tests use to put in fakes.
/// </summary>
internal sealed class FilyStores : IFilyStores
{
    /// <summary>
    /// The configuration key of the plug-in that provides the blob store, such as
    /// <c>Fily.S3Blobs</c>. Needed when more than one blob store plug-in is installed, as in the image.
    /// </summary>
    public const string BlobStorePluginKey = "Fily:BlobStore";

    /// <summary>
    /// The configuration key of the plug-in that provides the event bus, such as <c>Fily.Nats</c>.
    /// Without it, the bus of the database plug-in (the one that provides the metadata store) is used.
    /// </summary>
    public const string EventBusPluginKey = "Fily:EventBus";

    private readonly IServiceProvider _serviceProvider;
    private readonly PluginHost _pluginHost;
    private readonly IConfiguration _configuration;
    private IMetadataStore? _metadataStore;
    private IUserStore? _userStore;
    private IBlobStore? _blobStore;
    private ILeaseProvider? _leaseProvider;
    private IXmlRepository? _dataProtectionKeys;
    private IEventBus? _eventBus;
    private ISettingsStore? _settingsStore;
    private IPluginStateStore? _pluginStateStore;
    private IPluginDataProvider? _pluginDataProvider;

    /// <summary>Creates the stores; they are usable once <see cref="BindInfrastructure"/> has run.</summary>
    /// <param name="serviceProvider">The host's services.</param>
    /// <param name="pluginHost">The plug-in host.</param>
    /// <param name="configuration">The configuration that names the blob store and event bus plug-ins.</param>
    public FilyStores(IServiceProvider serviceProvider, PluginHost pluginHost, IConfiguration configuration)
    {
        _serviceProvider = serviceProvider;
        _pluginHost = pluginHost;
        _configuration = configuration;
        Events = new PluginEventBus(() => _eventBus ?? throw NotBound());
    }

    /// <summary>Gets the metadata store.</summary>
    public IMetadataStore Metadata => _metadataStore ?? throw NotBound();

    /// <summary>Gets the store of the people who have signed in.</summary>
    public IUserStore Users => _userStore ?? throw NotBound();

    /// <summary>Gets the blob store.</summary>
    public IBlobStore Blobs => _blobStore ?? throw NotBound();

    /// <summary>Gets the lease provider.</summary>
    public ILeaseProvider Leases => _leaseProvider ?? throw NotBound();

    /// <summary>Gets the event bus that reaches every pod; it ends a plug-in's subscriptions when the plug-in is unloaded.</summary>
    public IEventBus Events { get; }

    /// <summary>Gets the store of the values saved on the settings page.</summary>
    public ISettingsStore Settings => _settingsStore ?? throw NotBound();

    /// <summary>Gets the database plug-in's store of every plug-in's own data.</summary>
    public IPluginDataProvider PluginData => _pluginDataProvider ?? throw NotBound();

    /// <summary>Gets the store of the plug-ins page's states.</summary>
    public IPluginStateStore PluginStates => _pluginStateStore ?? throw NotBound();

    /// <summary>Gets the handler that turns finished uploads into files.</summary>
    public IUploadHandler UploadHandler => Require<IUploadHandler>();

    /// <summary>Gets the store of the Data Protection keys that all pods share.</summary>
    public IXmlRepository DataProtectionKeys => _dataProtectionKeys ?? throw NotBound();

    /// <summary>Gets the plug-in that signs people in.</summary>
    public ISignInProvider SignInProvider => Require<ISignInProvider>();

    /// <summary>Creates a plug-in's own data store.</summary>
    /// <param name="pluginKey">The plug-in's key; it names the plug-in's tables.</param>
    /// <returns>The store; it keeps nothing of the plug-in.</returns>
    public IPluginDataStore GetPluginData(string pluginKey)
    {
        return new PluginDataStore(pluginKey, () => PluginData);
    }

    /// <summary>Returns the plug-in that signs people in, if one is loaded.</summary>
    /// <returns>The sign-in provider, or <see langword="null"/>.</returns>
    public ISignInProvider? FindSignInProvider()
    {
        // shortcut: the first provider wins; several identity providers at once need a picker page.
        return Find<ISignInProvider>();
    }

    /// <summary>
    /// Returns whether unloading <paramref name="pluginKeys"/> would leave Fily without any plug-in
    /// that signs people in, so that nobody could sign in any more.
    /// </summary>
    /// <param name="pluginKeys">The plug-ins that would be unloaded, with their dependents.</param>
    /// <returns><see langword="true"/> if every loaded sign-in plug-in is among them.</returns>
    public bool WouldRemoveLastSignIn(IReadOnlyCollection<string> pluginKeys)
    {
        if (_serviceProvider.GetService<ISignInProvider>() is not null)
        {
            return false;
        }

        var providers = FindProviders<ISignInProvider>();
        return providers.Count > 0 && providers.All(k => pluginKeys.Contains(k, StringComparer.OrdinalIgnoreCase));
    }

    /// <summary>
    /// Checks that every infrastructure store is provided exactly once (or chosen by its setting) and
    /// binds the stores for the host's lifetime. Runs after the infrastructure plug-ins have loaded and
    /// before the other plug-ins load.
    /// </summary>
    /// <exception cref="InvalidOperationException">A store is missing, provided twice, or its setting names an unsuitable plug-in; the message lists every problem.</exception>
    public void BindInfrastructure()
    {
        var problems = new List<string>();
        _metadataStore = BindSingle<IMetadataStore>("metadata store", problems);
        _userStore = BindSingle<IUserStore>("user store", problems);
        _leaseProvider = BindSingle<ILeaseProvider>("lease provider", problems);
        _dataProtectionKeys = BindSingle<IXmlRepository>("Data Protection key store", problems);
        _settingsStore = BindSingle<ISettingsStore>("settings store", problems);
        _pluginStateStore = BindSingle<IPluginStateStore>("plug-in state store", problems);
        _pluginDataProvider = BindSingle<IPluginDataProvider>("plug-in data store", problems);
        _blobStore = string.IsNullOrWhiteSpace(_configuration[BlobStorePluginKey])
            ? BindSingle<IBlobStore>("blob store", problems)
            : BindSelected<IBlobStore>(BlobStorePluginKey, _configuration[BlobStorePluginKey]!, "blob store", problems);
        _eventBus = BindEventBus(problems);
        if (problems.Count > 0)
        {
            throw new InvalidOperationException("Fily cannot start: " + string.Join(" ", problems));
        }
    }

    private static InvalidOperationException NotBound()
    {
        return new InvalidOperationException("The infrastructure plug-ins are not loaded yet.");
    }

    private IEventBus? BindEventBus(List<string> problems)
    {
        if (_serviceProvider.GetService<IEventBus>() is { } eventBus)
        {
            return eventBus;
        }

        var pluginKey = _configuration[EventBusPluginKey];
        if (!string.IsNullOrWhiteSpace(pluginKey))
        {
            return BindSelected<IEventBus>(EventBusPluginKey, pluginKey, "event bus", problems);
        }

        // The default is the bus of the database plug-in, the one that provides the metadata store.
        var databasePluginKeys = FindProviders<IMetadataStore>();
        if (databasePluginKeys.Count != 1)
        {
            problems.Add($"Without a database plug-in there is no default event bus; install one, or set {EventBusPluginKey} to the plug-in that provides the event bus.");
            return null;
        }

        return BindSelected<IEventBus>(EventBusPluginKey, databasePluginKeys[0], "event bus", problems);
    }

    private TService? BindSingle<TService>(string serviceName, List<string> problems)
        where TService : class
    {
        if (_serviceProvider.GetService<TService>() is { } hostService)
        {
            return hostService;
        }

        var pluginKeys = FindProviders<TService>();
        if (pluginKeys.Count == 1)
        {
            return _pluginHost.GetPluginServices(pluginKeys[0]).GetRequiredService<TService>();
        }

        problems.Add(pluginKeys.Count == 0
            ? $"No infrastructure plug-in provides the {serviceName} ({typeof(TService).Name}); install one, such as EByte.Fily.Plugins.PostgreSql, EByte.Fily.Plugins.FileSystemBlobs or EByte.Fily.Plugins.S3Blobs."
            : $"The plug-ins {string.Join(", ", pluginKeys)} all provide the {serviceName} ({typeof(TService).Name}); install only one.");
        return null;
    }

    private TService? BindSelected<TService>(string settingKey, string pluginKey, string serviceName, List<string> problems)
        where TService : class
    {
        if (_serviceProvider.GetService<TService>() is { } hostService)
        {
            return hostService;
        }

        if (!_pluginHost.IsLoaded(pluginKey))
        {
            problems.Add($"{settingKey} names the plug-in {pluginKey}, which is not loaded as an infrastructure plug-in.");
            return null;
        }

        var service = _pluginHost.GetPluginServices(pluginKey).GetService<TService>();
        if (service is null)
        {
            problems.Add($"{settingKey} names the plug-in {pluginKey}, which provides no {serviceName}.");
        }

        return service;
    }

    private List<string> FindProviders<TService>()
        where TService : class
    {
        return _pluginHost.Plugins
            .Where(p => !p.IsContractPackage && Provides<TService>(p.Key))
            .Select(p => p.Key)
            .ToList();
    }

    private bool Provides<TService>(string pluginKey)
        where TService : class
    {
        try
        {
            return _pluginHost.GetPluginServices(pluginKey).GetService<TService>() is not null;
        }
        catch (InvalidOperationException)
        {
            // It registered one but cannot create it, such as an unconfigured S3 store next to the file
            // system store: it still counts, so the message says that two plug-ins compete.
            return true;
        }
    }

    private TService? Find<TService>()
        where TService : class
    {
        return _serviceProvider.GetService<TService>() ?? _pluginHost.GetService<TService>();
    }

    private TService Require<TService>()
        where TService : class
    {
        return Find<TService>()
            ?? throw new InvalidOperationException(
                $"No plug-in provides {typeof(TService).Name}. Install one that does, such as EByte.Fily.Plugins.Files or EByte.Fily.Plugins.Oidc.");
    }
}
