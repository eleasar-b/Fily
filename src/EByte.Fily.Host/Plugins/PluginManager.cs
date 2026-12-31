using EByte.Fily.Contracts.Identity;
using EByte.Fily.Contracts.Messaging;
using EByte.Fily.Contracts.Plugins;
using EByte.Fily.Host.Hosting;
using EByte.Fily.Host.Roles;
using EByte.Splicer;

namespace EByte.Fily.Host.Plugins;

/// <summary>
/// Keeps this instance's feature plug-ins in the state administrators set on the plug-ins page:
/// loads, unloads and reloads them when the state changes on any instance, and reports what runs here.
/// </summary>
internal sealed class PluginManager : BackgroundService
{
    /// <summary>The configuration key of the plug-ins the deployment switches off: plug-in keys, separated by commas.</summary>
    public const string DisabledKey = "Fily:Plugins:Disabled";

    /// <summary>The configuration key of this instance's name; the host name (in Kubernetes the pod's name) by default.</summary>
    public const string InstanceNameKey = "Fily:InstanceName";

    /// <summary>The event that tells every instance to apply the plug-in states.</summary>
    public const string ChangedTopic = "plugins.changed";

    /// <summary>How long a report counts; an instance that has not reported for longer has most likely stopped.</summary>
    public static readonly TimeSpan ReportLifetime = TimeSpan.FromMinutes(2);

    private static readonly TimeSpan _heartbeatInterval = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan _collectionTimeout = TimeSpan.FromSeconds(10);

    private readonly PluginHost _pluginHost;
    private readonly InfrastructureRoleLookup _infrastructureRoleLookup;
    private readonly IEventBus _eventBus;
    private readonly FeatureRoleLookup _featureRoleLookup;
    private readonly IConfiguration _configuration;
    private readonly ILogger<PluginManager> _logger;
    private readonly SemaphoreSlim _signal = new(0);
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly Dictionary<Guid, long> _appliedGenerations = [];
    private readonly Dictionary<Guid, (string Error, long Generation)> _failures = [];
    private readonly HashSet<Guid> _leaked = [];

    /// <summary>Creates the manager.</summary>
    /// <param name="pluginHost">The plug-in host.</param>
    /// <param name="infrastructureRoleLookup">Gives the store of the plug-in states.</param>
    /// <param name="eventBus">The event bus, for changes made on other pods.</param>
    /// <param name="featureRoleLookup">Finds the sign-in provider, for the start check.</param>
    /// <param name="configuration">The configuration, for the plug-in folder and the plug-ins the deployment switches off.</param>
    /// <param name="hostEnvironment">The host environment, for the plug-in folder.</param>
    /// <param name="logger">The logger.</param>
    public PluginManager(PluginHost pluginHost, InfrastructureRoleLookup infrastructureRoleLookup, IEventBus eventBus, FeatureRoleLookup featureRoleLookup, IConfiguration configuration, IHostEnvironment hostEnvironment, ILogger<PluginManager> logger)
    {
        _pluginHost = pluginHost;
        _infrastructureRoleLookup = infrastructureRoleLookup;
        _eventBus = eventBus;
        _featureRoleLookup = featureRoleLookup;
        _configuration = configuration;
        _logger = logger;
        PluginDirectory = Hosting.PluginDirectory.Resolve(configuration, hostEnvironment);
        var instanceName = configuration[InstanceNameKey];
        InstanceName = string.IsNullOrWhiteSpace(instanceName) ? Environment.MachineName : instanceName;
    }

    /// <summary>Gets the folder that holds one sub-folder per plug-in.</summary>
    public string PluginDirectory { get; }

    /// <summary>Gets this instance's name, as its reports carry it.</summary>
    public string InstanceName { get; }

    /// <summary>Gets the store of the plug-ins page's states, which only the host may use.</summary>
    public IPluginStateStore PluginStates => _infrastructureRoleLookup.Get<IPluginStateStore>();

    /// <summary>Reads every installed plug-in, loaded or not; contract packages and unreadable folders are left out.</summary>
    /// <returns>The plug-ins.</returns>
    public IReadOnlyList<PluginDescriptor> Inspect()
    {
        return InspectWithContracts().Where(d => !d.IsContractPackage).ToList();
    }

    /// <summary>Reads the roles of the installed plug-ins and which plug-in fills each role that exactly one fills.</summary>
    /// <returns>The roles and the choices.</returns>
    public (RoleCatalog Catalog, RoleSelection Selection) ReadRoles()
    {
        var all = InspectWithContracts();
        var roleCatalog = RoleCatalog.Build(all);
        return (roleCatalog, RoleSelection.Build(roleCatalog, all.Where(d => !d.IsContractPackage).ToList(), IsSwitchedOffByDeployment, _configuration));
    }

    /// <summary>
    /// Returns whether a plug-in must not run: the deployment switches it off, or other plug-ins fill
    /// every role it would fill that only one plug-in may fill.
    /// </summary>
    /// <param name="pluginKey">The plug-in's key.</param>
    /// <param name="roleSelection">Which plug-in fills each role.</param>
    /// <returns><see langword="true"/> if it stays switched off.</returns>
    public bool IsSwitchedOff(string pluginKey, RoleSelection roleSelection)
    {
        return IsSwitchedOffByDeployment(pluginKey) || roleSelection.InactiveReason(pluginKey) is not null;
    }

    /// <summary>
    /// Returns, by plug-in id, the roles a feature plug-in needs that no plug-in fills, so it cannot run.
    /// Plug-ins that are switched off or blocked do not count as filling a role.
    /// </summary>
    /// <param name="features">The installed feature plug-ins.</param>
    /// <param name="roleCatalog">The roles.</param>
    /// <param name="running">Whether a plug-in runs or is about to: switched-off and blocked ones do not.</param>
    /// <returns>The missing roles of each plug-in that misses some.</returns>
    public Dictionary<Guid, List<RoleDefinition>> MissingRoles(IReadOnlyList<PluginDescriptor> features, RoleCatalog roleCatalog, Func<PluginDescriptor, bool> running)
    {
        var plugins = Inspect().Where(running).ToList();
        var missing = new Dictionary<Guid, List<RoleDefinition>>();
        foreach (var feature in features.Where(running))
        {
            var roles = roleCatalog.NeedsOf(feature)
                .Where(n => n.Kind == ServiceDependencyKind.Required)
                .Select(n => roleCatalog.Find(n.RoleKey))
                .OfType<RoleDefinition>()
                .Where(r => r.DefinedBy is not null && !plugins.Any(p => roleCatalog.Provides(p, r.Key)))
                .ToList();
            if (roles.Count > 0)
            {
                missing[feature.Id] = roles;
            }
        }

        return missing;
    }

    /// <summary>Reads every installed plug-in and contract package, loaded or not; unreadable folders are left out.</summary>
    /// <returns>The plug-ins and contract packages.</returns>
    public IReadOnlyList<PluginDescriptor> InspectWithContracts()
    {
        return Directory.Exists(PluginDirectory)
            ? PluginHost.InspectAll(PluginDirectory).Select(i => i.Descriptor).OfType<PluginDescriptor>().ToList()
            : [];
    }

    /// <summary>Returns whether the deployment switches a plug-in off.</summary>
    /// <param name="pluginKey">The plug-in's key.</param>
    /// <returns><see langword="true"/> if <see cref="DisabledKey"/> names it.</returns>
    public bool IsSwitchedOffByDeployment(string pluginKey)
    {
        return (_configuration[DisabledKey] ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Contains(pluginKey, StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Returns which feature plug-ins must not run, and why: switched off by the deployment or an
    /// administrator, or needing such a plug-in.
    /// </summary>
    /// <param name="features">The installed feature plug-ins.</param>
    /// <param name="desiredStates">What administrators have set, by plug-in id.</param>
    /// <param name="roleSelection">Which plug-in fills each role; plug-ins left out stay switched off.</param>
    /// <returns>By plug-in id, the switched-off plug-ins it waits for; empty for one that is switched off itself.</returns>
    public Dictionary<Guid, HashSet<Guid>> Blocked(IReadOnlyList<PluginDescriptor> features, IReadOnlyDictionary<Guid, PluginDesiredState> desiredStates, RoleSelection roleSelection)
    {
        var switchedOff = features
            .Where(f => IsSwitchedOff(f.Key, roleSelection) || (desiredStates.TryGetValue(f.Id, out var desiredState) && !desiredState.Loaded))
            .Select(f => f.Id);
        return PluginGraph.Blocked(features, switchedOff);
    }

    /// <summary>
    /// Loads the feature plug-ins at start, in the state administrators left them. A plug-in that fails
    /// is reported as failed on the plug-ins page and Fily starts without it, unless that leaves nobody
    /// able to sign in: then the start stops, so that a broken rollout halts instead of serving an
    /// unusable instance.
    /// </summary>
    /// <returns>The number of feature plug-ins loaded.</returns>
    /// <exception cref="PluginException">A feature plug-in failed to load and no plug-in signs people in.</exception>
    public int LoadFeatures()
    {
        foreach (var pluginInspection in Directory.Exists(PluginDirectory) ? PluginHost.InspectAll(PluginDirectory) : [])
        {
            if (pluginInspection.Error is not null)
            {
                PluginsLog.FolderUnreadable(_logger, pluginInspection.Directory, pluginInspection.Error);
            }
        }

        if (ApplyAsync(CancellationToken.None).GetAwaiter().GetResult() is { } pluginException && _featureRoleLookup.Find<ISignInProvider>() is null)
        {
            throw pluginException;
        }

        return Inspect().Count(d => !PluginHostExtensions.IsInfrastructure(d) && _pluginHost.IsLoaded(d.Key));
    }

    /// <summary>Asks this instance to apply the plug-in states soon, in the background.</summary>
    public void RequestApply()
    {
        _signal.Release();
    }

    /// <summary>
    /// Brings the feature plug-ins in line with what administrators set: unloads switched-off ones,
    /// reloads those a reload was asked for, and loads the others. Runs one at a time.
    /// </summary>
    /// <param name="cancellationToken">Cancels reading the states.</param>
    /// <returns>The error of plug-ins that failed to load, or <see langword="null"/>.</returns>
    public async Task<PluginException?> ApplyAsync(CancellationToken cancellationToken)
    {
        var desiredStates = (await PluginStates.GetDesiredStatesAsync(cancellationToken)).ToDictionary(d => d.PluginId);
        var features = Inspect().Where(d => !PluginHostExtensions.IsInfrastructure(d)).ToList();
        var (roleCatalog, roleSelection) = ReadRoles();
        var blocked = Blocked(features, desiredStates, roleSelection);
        var missingRoles = MissingRoles(features, roleCatalog, p => !blocked.ContainsKey(p.Id) && !IsSwitchedOff(p.Key, roleSelection));
        await _gate.WaitAsync(cancellationToken);
        try
        {
            foreach (var feature in features.Where(f => blocked.ContainsKey(f.Id) && _pluginHost.IsLoaded(f.Key)))
            {
                // A dependent may already have gone with an earlier one.
                if (_pluginHost.IsLoaded(feature.Key))
                {
                    Unload(feature, features);
                }
            }

            // A failed plug-in that is now switched off is simply unloaded, no longer failed.
            foreach (var pluginId in blocked.Keys)
            {
                _failures.Remove(pluginId);
            }

            foreach (var feature in features.Where(f => !blocked.ContainsKey(f.Id) && _pluginHost.IsLoaded(f.Key)))
            {
                if (desiredStates.TryGetValue(feature.Id, out var desiredState)
                    && _appliedGenerations.TryGetValue(feature.Id, out var appliedGeneration)
                    && desiredState.ReloadGeneration > appliedGeneration)
                {
                    Reload(feature, features, desiredState.Generation);
                }
            }

            foreach (var (pluginId, roles) in missingRoles)
            {
                _failures[pluginId] = (MissingRolesError(roles), GenerationOf(desiredStates, pluginId));
            }

            var candidates = features.Where(f => !blocked.ContainsKey(f.Id) && !missingRoles.ContainsKey(f.Id) && !_pluginHost.IsLoaded(f.Key)
                && !(_failures.TryGetValue(f.Id, out var failure) && failure.Generation >= GenerationOf(desiredStates, f.Id))).ToList();
            var pluginException = candidates.Count > 0 ? Load(features, blocked, missingRoles.Keys.ToHashSet(), roleSelection, desiredStates) : null;

            foreach (var feature in features)
            {
                _appliedGenerations[feature.Id] = GenerationOf(desiredStates, feature.Id);
            }

            return pluginException;
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>Reports the state of every plug-in on this instance.</summary>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>A task that completes when the report is saved.</returns>
    public async Task ReportAsync(CancellationToken cancellationToken)
    {
        List<PluginInstanceState> states;
        await _gate.WaitAsync(cancellationToken);
        try
        {
            states = Inspect().Select(d => new PluginInstanceState(d.Id, StateOf(d), _failures.TryGetValue(d.Id, out var failure) && !_pluginHost.IsLoaded(d.Key) ? failure.Error : null, _appliedGenerations.GetValueOrDefault(d.Id))).ToList();
        }
        finally
        {
            _gate.Release();
        }

        await PluginStates.ReportAsync(InstanceName, states, cancellationToken);
    }

    /// <inheritdoc />
    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        await base.StopAsync(cancellationToken);
        try
        {
            await PluginStates.RemoveReportAsync(InstanceName, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // The report runs out on its own after ReportLifetime.
            PluginsLog.ApplyFailed(_logger, ex);
        }
    }

    private Task OnChangedAsync(EventMessage eventMessage, CancellationToken cancellationToken)
    {
        RequestApply();
        return Task.CompletedTask;
    }

    private Task OnConnectedAsync(CancellationToken cancellationToken)
    {
        RequestApply();
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var changedSubscription = _eventBus.Subscribe(ChangedTopic, OnChangedAsync);
        // Events missed while the bus was away are caught up by applying again.
        using var connectedSubscription = _eventBus.SubscribeConnected(OnConnectedAsync);
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await ApplyAsync(stoppingToken);
                await ReportAsync(stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                PluginsLog.ApplyFailed(_logger, ex);
            }

            try
            {
                // The heartbeat also catches up on changes whose event got lost.
                await _signal.WaitAsync(_heartbeatInterval, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                return;
            }

            while (await _signal.WaitAsync(0, CancellationToken.None))
            {
                // Several requests that came in meanwhile need one run.
            }
        }
    }

    private static long GenerationOf(IReadOnlyDictionary<Guid, PluginDesiredState> desiredStates, Guid pluginId)
    {
        return desiredStates.TryGetValue(pluginId, out var desiredState) ? desiredState.Generation : 0;
    }

    private static string ErrorFor(PluginException pluginException, string pluginKey)
    {
        var lines = pluginException.Message.Split(Environment.NewLine).Where(l => l.Contains($"'{pluginKey}'", StringComparison.OrdinalIgnoreCase)).ToList();
        return lines.Count > 0 ? string.Join(Environment.NewLine, lines) : pluginException.Message;
    }

    private PluginRunState StateOf(PluginDescriptor pluginDescriptor)
    {
        return _pluginHost.IsLoaded(pluginDescriptor.Key) ? PluginRunState.Loaded
            : _failures.ContainsKey(pluginDescriptor.Id) ? PluginRunState.Failed
            : _leaked.Contains(pluginDescriptor.Id) ? PluginRunState.Leaked
            : PluginRunState.Unloaded;
    }

    private void Unload(PluginDescriptor feature, IReadOnlyList<PluginDescriptor> features)
    {
        PluginsLog.Unloading(_logger, feature.Key);
        var unloadResult = _pluginHost.Unload(feature.Key);
        if (!unloadResult.WaitForCollection(_collectionTimeout))
        {
            var stillAlive = unloadResult.StillAlive;
            PluginsLog.Leaked(_logger, string.Join(", ", stillAlive));
            // shortcut: a leak found here stays reported until the plug-in loads again, even if the memory is freed later.
            _leaked.UnionWith(features.Where(f => stillAlive.Contains(f.Key, StringComparer.OrdinalIgnoreCase)).Select(f => f.Id));
        }
    }

    private void Reload(PluginDescriptor feature, IReadOnlyList<PluginDescriptor> features, long generation)
    {
        PluginsLog.Reloading(_logger, feature.Key);
        try
        {
            var reloadResult = _pluginHost.Reload(feature.Key);
            if (!reloadResult.Unloaded.WaitForCollection(_collectionTimeout))
            {
                PluginsLog.Leaked(_logger, string.Join(", ", reloadResult.Unloaded.StillAlive));
            }
        }
        catch (PluginException ex)
        {
            PluginsLog.LoadFailed(_logger, ex);
            foreach (var pluginDescriptor in features.Where(f => !_pluginHost.IsLoaded(f.Key) && (f.Id == feature.Id || ex.Message.Contains($"'{f.Key}'", StringComparison.OrdinalIgnoreCase))))
            {
                _failures[pluginDescriptor.Id] = (ErrorFor(ex, pluginDescriptor.Key), generation);
            }
        }
    }

    private static string MissingRolesError(List<RoleDefinition> roles)
    {
        return $"Needs the role {string.Join(", ", roles.Select(r => r.Name))}, which no installed plug-in provides. Install a plug-in that provides it, then reload.";
    }

    private PluginException? Load(
        IReadOnlyList<PluginDescriptor> features,
        Dictionary<Guid, HashSet<Guid>> blocked,
        HashSet<Guid> missingRoles,
        RoleSelection roleSelection,
        IReadOnlyDictionary<Guid, PluginDesiredState> desiredStates)
    {
        var featureIds = features.Select(f => f.Id).ToHashSet();
        PluginException? pluginException = null;
        try
        {
            // Infrastructure plug-ins are loaded already (or switched off) and contract packages come along when needed.
            _pluginHost.LoadAll(PluginDirectory, d => featureIds.Contains(d.Id) ? !blocked.ContainsKey(d.Id) && !missingRoles.Contains(d.Id) : !IsSwitchedOff(d.Key, roleSelection));
        }
        catch (PluginException ex)
        {
            PluginsLog.LoadFailed(_logger, ex);
            pluginException = ex;
        }

        foreach (var feature in features.Where(f => !blocked.ContainsKey(f.Id) && !missingRoles.Contains(f.Id)))
        {
            if (_pluginHost.IsLoaded(feature.Key))
            {
                _failures.Remove(feature.Id);
                _leaked.Remove(feature.Id);
            }
            else
            {
                _failures[feature.Id] = (pluginException is null ? "The plug-in was not loaded." : ErrorFor(pluginException, feature.Key), GenerationOf(desiredStates, feature.Id));
            }
        }

        return pluginException;
    }
}
