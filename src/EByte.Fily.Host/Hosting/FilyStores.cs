using EByte.Fily.Contracts;
using EByte.Fily.Contracts.Coordination;
using EByte.Fily.Contracts.Identity;
using EByte.Fily.Contracts.Messaging;
using EByte.Fily.Contracts.Metadata;
using EByte.Fily.Contracts.Storage;
using EByte.Fily.Contracts.Uploads;
using EByte.Fily.Host.Messaging;
using EByte.Splicer;
using Microsoft.AspNetCore.DataProtection.Repositories;

namespace EByte.Fily.Host.Hosting;

/// <summary>
/// Finds the stores that plug-ins provide. It looks them up on every call and never keeps them, so
/// a plug-in can be unloaded and replaced while the host runs. A service registered in the host's
/// own container wins, which tests use to put in fakes.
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

    /// <summary>Creates the lookup.</summary>
    /// <param name="serviceProvider">The host's services.</param>
    /// <param name="pluginHost">The plug-in host.</param>
    /// <param name="configuration">The configuration that names the blob store plug-in.</param>
    public FilyStores(IServiceProvider serviceProvider, PluginHost pluginHost, IConfiguration configuration)
    {
        _serviceProvider = serviceProvider;
        _pluginHost = pluginHost;
        _configuration = configuration;
        Events = new PluginEventBus(RequireEventBus);
    }

    /// <summary>Gets the metadata store.</summary>
    public IMetadataStore Metadata => Require<IMetadataStore>();

    /// <summary>Gets the store of the people who have signed in.</summary>
    public IUserStore Users => Require<IUserStore>();

    /// <summary>Gets the blob store.</summary>
    public IBlobStore Blobs => RequireBlobStore();

    /// <summary>Gets the lease provider.</summary>
    public ILeaseProvider Leases => Require<ILeaseProvider>();

    /// <summary>Gets the event bus that reaches every pod; it ends a plug-in's subscriptions when the plug-in is unloaded.</summary>
    public IEventBus Events { get; }

    /// <summary>Gets the handler that turns finished uploads into files.</summary>
    public IUploadHandler UploadHandler => Require<IUploadHandler>();

    /// <summary>Gets the store of the Data Protection keys that all pods share.</summary>
    public IXmlRepository DataProtectionKeys => Require<IXmlRepository>();

    /// <summary>Gets the plug-in that signs people in.</summary>
    public ISignInProvider SignInProvider => Require<ISignInProvider>();

    /// <summary>Returns the plug-in that signs people in, if one is loaded.</summary>
    /// <returns>The sign-in provider, or <see langword="null"/>.</returns>
    public ISignInProvider? FindSignInProvider()
    {
        // shortcut: the first provider wins; several identity providers at once need a picker page.
        return Find<ISignInProvider>();
    }

    /// <summary>Returns the store of the Data Protection keys, if a plug-in provides one.</summary>
    /// <returns>The key store, or <see langword="null"/>.</returns>
    public IXmlRepository? FindDataProtectionKeys()
    {
        return Find<IXmlRepository>();
    }

    private IBlobStore RequireBlobStore()
    {
        var pluginKey = _configuration[BlobStorePluginKey];
        if (string.IsNullOrWhiteSpace(pluginKey) || _serviceProvider.GetService<IBlobStore>() is not null)
        {
            return Require<IBlobStore>();
        }

        return RequireFromPlugin<IBlobStore>(BlobStorePluginKey, pluginKey, "blob store");
    }

    private IEventBus RequireEventBus()
    {
        if (_serviceProvider.GetService<IEventBus>() is { } eventBus)
        {
            return eventBus;
        }

        var pluginKey = _configuration[EventBusPluginKey];
        if (string.IsNullOrWhiteSpace(pluginKey))
        {
            pluginKey = FindDatabasePluginKey()
                ?? throw new InvalidOperationException($"No database plug-in is loaded, so there is no default event bus. Install one, or set {EventBusPluginKey} to the plug-in that provides the event bus.");
        }

        return RequireFromPlugin<IEventBus>(EventBusPluginKey, pluginKey, "event bus");
    }

    // The database plug-in is the one that provides the metadata store.
    private string? FindDatabasePluginKey()
    {
        return _pluginHost.Plugins
            .FirstOrDefault(p => !p.IsContractPackage && _pluginHost.GetPluginServices(p.Key).GetService<IMetadataStore>() is not null)
            ?.Key;
    }

    private TService RequireFromPlugin<TService>(string settingKey, string pluginKey, string serviceName)
        where TService : class
    {
        if (!_pluginHost.IsLoaded(pluginKey))
        {
            throw new InvalidOperationException($"{settingKey} names the plug-in {pluginKey}, which is not loaded.");
        }

        return _pluginHost.GetPluginServices(pluginKey).GetService<TService>()
            ?? throw new InvalidOperationException($"{settingKey} names the plug-in {pluginKey}, which provides no {serviceName}.");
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
                $"No plug-in provides {typeof(TService).Name}. Install one that does, such as EByte.Fily.Plugins.Files, EByte.Fily.Plugins.PostgreSql, EByte.Fily.Plugins.FileSystemBlobs, EByte.Fily.Plugins.S3Blobs or EByte.Fily.Plugins.Oidc.");
    }
}
