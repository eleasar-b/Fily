using System.Reflection;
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
using EByte.Fily.Host.Roles;
using EByte.Splicer;
using Microsoft.AspNetCore.DataProtection.Repositories;

namespace EByte.Fily.Host.Hosting;

/// <summary>
/// Gives the host access to the services of the plug-ins that fill the infrastructure roles (metadata
/// store, event bus, plug-in data, blob store; the Data Protection keys come from the metadata store's
/// plug-in). They are checked and bound once, after the infrastructure plug-ins have loaded; those
/// plug-ins are never unloaded, so keeping them is safe. Services of feature plug-ins, which can be
/// unloaded, are looked up on every call. <see cref="InfrastructureOverrides"/> in the host's container
/// win, which tests use to put in fakes.
/// </summary>
internal sealed class FilyStores
{
    private readonly IServiceProvider _serviceProvider;
    private readonly PluginHost _pluginHost;
    private readonly InfrastructureOverrides _infrastructureOverrides;
    private IMetadataStore? _metadataStore;
    private IUserStore? _userStore;
    private IBlobStore? _blobStore;
    private ILeaseProvider? _leaseProvider;
    private IXmlRepository? _dataProtectionKeys;
    private IEventBus? _eventBus;
    private IPluginStateStore? _pluginStateStore;
    private IPluginDataProvider? _pluginDataProvider;

    /// <summary>Creates the stores; they are usable once <see cref="BindInfrastructure"/> has run.</summary>
    /// <param name="serviceProvider">The host's services.</param>
    /// <param name="pluginHost">The plug-in host.</param>
    public FilyStores(IServiceProvider serviceProvider, PluginHost pluginHost)
    {
        _serviceProvider = serviceProvider;
        _pluginHost = pluginHost;
        _infrastructureOverrides = serviceProvider.GetService<InfrastructureOverrides>() ?? new InfrastructureOverrides();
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
    /// Returns the key of the plug-in that provides a sign-in provider, or its assembly's name for one
    /// that the host itself registers, as tests do.
    /// </summary>
    /// <param name="signInProvider">The provider.</param>
    /// <returns>The key, such as <c>Fily.Oidc</c>.</returns>
    public static string SignInPluginKeyOf(ISignInProvider signInProvider)
    {
        var assembly = signInProvider.GetType().Assembly;
        return assembly.GetCustomAttribute<SplicerPluginAttribute>()?.Key ?? assembly.GetName().Name ?? "";
    }

    /// <summary>
    /// Binds the services of the plug-ins chosen for the infrastructure roles for the host's lifetime.
    /// Runs after the infrastructure plug-ins have loaded and before the other plug-ins load.
    /// </summary>
    /// <param name="roleSelection">Which plug-in fills each role.</param>
    /// <exception cref="InvalidOperationException">A role has no plug-in, no choice among several, or its plug-in is not loaded; the message lists every problem.</exception>
    public void BindInfrastructure(RoleSelection roleSelection)
    {
        var problems = new List<string>();
        var metadataPlugin = roleSelection.Selected(RoleCatalog.FilyRoleOf<IMetadataStore>().Key);
        _metadataStore = _infrastructureOverrides.MetadataStore ?? Bind<IMetadataStore>(metadataPlugin, problems);
        _userStore = _infrastructureOverrides.UserStore ?? Bind<IUserStore>(metadataPlugin, problems);
        _leaseProvider = _infrastructureOverrides.LeaseProvider ?? Bind<ILeaseProvider>(metadataPlugin, problems);
        _pluginStateStore = _infrastructureOverrides.PluginStateStore ?? Bind<IPluginStateStore>(metadataPlugin, problems);
        _dataProtectionKeys = _infrastructureOverrides.DataProtectionKeys ?? Bind<IXmlRepository>(metadataPlugin, problems, "Data Protection key store");
        _pluginDataProvider = _infrastructureOverrides.PluginDataProvider
            ?? Bind<IPluginDataProvider>(roleSelection.Selected(RoleCatalog.FilyRoleOf<IPluginDataProvider>().Key), problems);
        _blobStore = _infrastructureOverrides.BlobStore ?? Bind<IBlobStore>(roleSelection.Selected(RoleCatalog.FilyRoleOf<IBlobStore>().Key), problems);
        _eventBus = _infrastructureOverrides.EventBus ?? Bind<IEventBus>(roleSelection.Selected(RoleCatalog.FilyRoleOf<IEventBus>().Key), problems);
        // The choices also cover roles that plug-ins define; a wrong or missing choice there stops the start too.
        if (problems.Count > 0 || roleSelection.Problems.Count > 0)
        {
            throw new InvalidOperationException("Fily cannot start: " + string.Join(" ", roleSelection.Problems.Concat(problems).Distinct()));
        }
    }

    private static InvalidOperationException NotBound()
    {
        return new InvalidOperationException("The infrastructure plug-ins are not loaded yet.");
    }

    private TService? Bind<TService>(string? pluginKey, List<string> problems, string? serviceName = null)
        where TService : class
    {
        // The Data Protection key store has no role of its own; it comes with the metadata store, whose problems are reported already.
        if (serviceName is not null && pluginKey is null)
        {
            return null;
        }

        var roleText = serviceName ?? $"{RoleCatalog.FilyRoleOf<TService>().Name} ({RoleCatalog.FilyRoleOf<TService>().Key})";
        if (pluginKey is null)
        {
            problems.Add($"No infrastructure plug-in provides the {roleText}; install one, such as EByte.Fily.Plugins.PostgreSql, EByte.Fily.Plugins.FileSystemBlobs or EByte.Fily.Plugins.S3Blobs.");
            return null;
        }

        if (!_pluginHost.IsLoaded(pluginKey))
        {
            problems.Add($"{pluginKey} provides the {roleText} but is not loaded as an infrastructure plug-in.");
            return null;
        }

        var service = _pluginHost.GetPluginServices(pluginKey).GetService<TService>();
        if (service is null)
        {
            problems.Add($"{pluginKey} registers no {typeof(TService).Name} for the {roleText}.");
        }

        return service;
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
