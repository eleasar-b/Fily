using EByte.Fily.Contracts;
using EByte.Fily.Contracts.Identity;
using EByte.Fily.Contracts.Messaging;
using EByte.Fily.Contracts.Plugins;
using EByte.Fily.Contracts.Problems;
using EByte.Fily.Host.Hosting;
using EByte.Fily.Host.Problems;
using EByte.Fily.Host.Roles;
using EByte.Fily.Host.Settings;
using EByte.Splicer;
using Microsoft.AspNetCore.Mvc;

namespace EByte.Fily.Host.Plugins;

/// <summary>The plug-ins page's API: the installed plug-ins and loading, unloading and reloading them on every instance; administrators only.</summary>
/// <param name="pluginManager">Reads and changes the plug-ins' desired states.</param>
/// <param name="pluginHost">The plug-in host.</param>
/// <param name="eventBus">Tells every instance about a change.</param>
/// <param name="settingsLayer">The settings, for the plug-ins' sections and who switches them off.</param>
/// <param name="timeProvider">The clock, for which instance reports are recent.</param>
[ApiController]
// One section for the host in the API documentation, next to one per plug-in controller.
[Tags("Fily")]
[AdminOnly]
[Route("/api/admin/plugins")]
[ProducesProblems(typeof(FilyProblems), nameof(FilyProblems.Forbidden))]
internal sealed class AdminPluginController(PluginManager pluginManager, PluginHost pluginHost, IEventBus eventBus, SettingsLayer settingsLayer, TimeProvider timeProvider) : ControllerBase
{
    /// <summary>Returns the installed plug-ins, contract packages left out, with their state on every instance.</summary>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The plug-ins, infrastructure first, then by name.</returns>
    [HttpGet]
    public async Task<List<AdminPlugin>> GetPlugins(CancellationToken cancellationToken)
    {
        var allPlugins = pluginManager.InspectWithContracts();
        var plugins = allPlugins.Where(p => !p.IsContractPackage).ToList();
        var (roleCatalog, roleSelection) = pluginManager.ReadRoles();
        var hostServices = HttpContext.RequestServices;
        var loadedPlugins = plugins.Where(p => pluginHost.IsLoaded(p.Key)).ToList();
        var desiredStates = (await pluginManager.PluginStates.GetDesiredStatesAsync(cancellationToken)).ToDictionary(d => d.PluginId);
        var reports = await pluginManager.PluginStates.GetReportsAsync(timeProvider.GetUtcNow() - PluginManager.ReportLifetime, cancellationToken);
        var features = plugins.Where(p => !PluginHostExtensions.IsInfrastructure(p)).ToList();
        var blocked = pluginManager.Blocked(features, desiredStates, roleSelection);
        var lockedBy = settingsLayer.Describe(PluginManager.DisabledKey).LockedBy ?? PluginManager.DisabledKey.Replace(":", "__", StringComparison.Ordinal);
        var sections = settingsLayer.Sections;
        var names = plugins.ToDictionary(p => p.Id, p => new PluginReference(p.Key, p.DisplayName));
        var unloading = plugins.Where(p => desiredStates.TryGetValue(p.Id, out var d) && !d.Loaded).Select(p => p.Key).ToList();
        return plugins
            .Select(p =>
            {
                var isInfrastructure = PluginHostExtensions.IsInfrastructure(p);
                var isLoadedHere = pluginHost.IsLoaded(p.Key);
                var dependents = isLoadedHere ? DependentsOf(pluginHost, p.Key, roleCatalog) : [];
                var switchedOff = pluginManager.IsSwitchedOffByDeployment(p.Key);
                return new AdminPlugin(
                    p.Id,
                    p.Key,
                    p.DisplayName,
                    p.Version,
                    p.Authors,
                    p.Description,
                    isInfrastructure ? PluginStage.Infrastructure : PluginStage.Feature,
                    !switchedOff && roleSelection.InactiveReason(p.Key) is null && (isInfrastructure || !(desiredStates.TryGetValue(p.Id, out var desiredState) && !desiredState.Loaded)),
                    desiredStates.TryGetValue(p.Id, out var state) ? state.Generation : 0,
                    switchedOff ? lockedBy : null,
                    !isInfrastructure && isLoadedHere ? RoleGuard.UnloadBlockedReason(roleCatalog, loadedPlugins, [p.Key, .. dependents.Select(d => d.Key), .. unloading], hostServices) : null,
                    dependents,
                    blocked.TryGetValue(p.Id, out var reasons) ? reasons.Select(r => names[r]).ToList() : [],
                    sections.FirstOrDefault(s => string.Equals(s.PluginKey, p.Key, StringComparison.OrdinalIgnoreCase))?.Section,
                    reports
                        .Select(r => (r.Instance, State: r.States.FirstOrDefault(s => s.PluginId == p.Id)))
                        .Where(r => r.State is not null)
                        .Select(r => new AdminPluginInstance(r.Instance, r.State!.State, r.State.Error, r.State.Generation))
                        .ToList(),
                    roleSelection.InactiveReason(p.Key),
                    AdminRoleView.Provides(roleCatalog, p),
                    AdminRoleView.Needs(roleCatalog, p, plugins, pluginHost.IsLoaded, hostServices),
                    AdminRoleView.Technical(p, allPlugins));
            })
            .OrderBy(p => p.Stage)
            .ThenBy(p => p.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    /// <summary>Returns the roles: who provides and who needs each one.</summary>
    /// <returns>The roles.</returns>
    [HttpGet("roles")]
    public List<AdminRole> GetRoles()
    {
        var (roleCatalog, roleSelection) = pluginManager.ReadRoles();
        return AdminRoleView.Roles(roleCatalog, roleSelection, pluginManager.Inspect(), pluginHost.IsLoaded, HttpContext.RequestServices);
    }

    /// <summary>Unloads a feature plug-in on every instance, unless other plug-ins still need what it provides.</summary>
    /// <param name="id">The plug-in's id.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>202 once saved and sent; 404 for an unknown plug-in; 409 when it cannot be unloaded.</returns>
    [HttpPost("{id:guid}/unload")]
    [ProducesProblems(typeof(FilyProblems), nameof(FilyProblems.NotFound))]
    [ProducesProblems(typeof(HostProblems),
        nameof(HostProblems.InfrastructurePlugin), nameof(HostProblems.PluginSwitchedOff), nameof(HostProblems.PluginInactive),
        nameof(HostProblems.PluginInUse))]
    public async Task<IActionResult> Unload(Guid id, CancellationToken cancellationToken)
    {
        return await ChangeAsync(id, loaded: false, reload: false, await UnloadingAsync(cancellationToken), cancellationToken);
    }

    /// <summary>Loads a feature plug-in on every instance.</summary>
    /// <param name="id">The plug-in's id.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>202 once saved and sent; 404 for an unknown plug-in; 409 when it cannot be loaded.</returns>
    [HttpPost("{id:guid}/load")]
    [ProducesProblems(typeof(FilyProblems), nameof(FilyProblems.NotFound))]
    [ProducesProblems(typeof(HostProblems),
        nameof(HostProblems.InfrastructurePlugin), nameof(HostProblems.PluginSwitchedOff), nameof(HostProblems.PluginInactive),
        nameof(HostProblems.PluginNeedsOthers))]
    public Task<IActionResult> Load(Guid id, CancellationToken cancellationToken)
    {
        return ChangeAsync(id, loaded: true, reload: false, [], cancellationToken);
    }

    /// <summary>Reloads a loaded feature plug-in on every instance.</summary>
    /// <param name="id">The plug-in's id.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>202 once saved and sent; 404 for an unknown plug-in; 409 when it cannot be reloaded.</returns>
    [HttpPost("{id:guid}/reload")]
    [ProducesProblems(typeof(FilyProblems), nameof(FilyProblems.NotFound))]
    [ProducesProblems(typeof(HostProblems),
        nameof(HostProblems.InfrastructurePlugin), nameof(HostProblems.PluginSwitchedOff), nameof(HostProblems.PluginInactive),
        nameof(HostProblems.PluginNeedsOthers), nameof(HostProblems.PluginUnloaded))]
    public Task<IActionResult> Reload(Guid id, CancellationToken cancellationToken)
    {
        return ChangeAsync(id, loaded: true, reload: true, [], cancellationToken);
    }

    // unloading: the plug-ins already switched off, which an unload must not count on.
    private async Task<IActionResult> ChangeAsync(
        Guid id,
        bool loaded,
        bool reload,
        IReadOnlyCollection<string> unloading,
        CancellationToken cancellationToken)
    {
        var plugins = pluginManager.Inspect();
        var pluginDescriptor = plugins.FirstOrDefault(p => p.Id == id);
        if (pluginDescriptor is null)
        {
            return NotFound();
        }

        if (PluginHostExtensions.IsInfrastructure(pluginDescriptor))
        {
            throw new ProblemException(HostProblems.InfrastructurePlugin);
        }

        if (pluginManager.IsSwitchedOffByDeployment(pluginDescriptor.Key))
        {
            throw new ProblemException(HostProblems.PluginSwitchedOff, new ProblemParameter("setting", PluginManager.DisabledKey.Replace(":", "__", StringComparison.Ordinal)));
        }

        var (_, roleSelection) = pluginManager.ReadRoles();
        if (roleSelection.InactiveReason(pluginDescriptor.Key) is { } inactiveReason)
        {
            throw new ProblemException(HostProblems.PluginInactive, new ProblemParameter("reason", inactiveReason));
        }

        if (loaded)
        {
            var desiredStates = (await pluginManager.PluginStates.GetDesiredStatesAsync(cancellationToken)).ToDictionary(d => d.PluginId);
            if (reload && desiredStates.TryGetValue(id, out var desiredState) && !desiredState.Loaded)
            {
                throw new ProblemException(HostProblems.PluginUnloaded);
            }

            // Asked without the plug-in itself, which is about to be switched on.
            var features = plugins.Where(p => !PluginHostExtensions.IsInfrastructure(p)).ToList();
            var blockedBy = pluginManager.Blocked(features, desiredStates.Where(d => d.Key != id).ToDictionary(), roleSelection).GetValueOrDefault(id);
            if (blockedBy is { Count: > 0 })
            {
                var pluginNames = string.Join(", ", features.Where(f => blockedBy.Contains(f.Id)).Select(f => f.DisplayName));
                throw new ProblemException(HostProblems.PluginNeedsOthers, new ProblemParameter("plugins", pluginNames));
            }
        }

        if (!loaded && pluginHost.IsLoaded(pluginDescriptor.Key))
        {
            var (roleCatalog, _) = pluginManager.ReadRoles();
            var loadedPlugins = plugins.Where(p => pluginHost.IsLoaded(p.Key)).ToList();
            if (RoleGuard.UnloadBlockedReason(roleCatalog, loadedPlugins, [pluginDescriptor.Key, .. pluginHost.GetDependents(pluginDescriptor.Key), .. unloading], HttpContext.RequestServices) is { } reason)
            {
                throw new ProblemException(HostProblems.PluginInUse, new ProblemParameter("reason", reason));
            }
        }

        await pluginManager.PluginStates.SetDesiredStateAsync(id, loaded, reload, HttpContext.GetUserAccount().Name, cancellationToken);
        try
        {
            await eventBus.PublishAsync(PluginManager.ChangedTopic, "{}", cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            PluginsLog.PublishFailed(HttpContext.RequestServices.GetRequiredService<ILogger<PluginManager>>(), ex);
            pluginManager.RequestApply();
        }

        return Accepted();
    }

    // Plug-ins already switched off but maybe not yet unloaded here: a second unload right after the
    // first must not take the last sign-in plug-in with it.
    private async Task<List<string>> UnloadingAsync(CancellationToken cancellationToken)
    {
        var switchedOff = (await pluginManager.PluginStates.GetDesiredStatesAsync(cancellationToken)).Where(d => !d.Loaded).Select(d => d.PluginId).ToHashSet();
        return pluginManager.Inspect().Where(p => switchedOff.Contains(p.Id)).Select(p => p.Key).ToList();
    }

    // Each dependent hangs below a plug-in it needs, so the page can draw what goes with the unload as a tree.
    private static List<PluginDependent> DependentsOf(PluginHost pluginHost, string pluginKey, RoleCatalog roleCatalog)
    {
        var loadedPlugins = pluginHost.Plugins.ToDictionary(p => p.Key, StringComparer.OrdinalIgnoreCase);
        var dependents = pluginHost.GetDependents(pluginKey)
            .Select(k => loadedPlugins.GetValueOrDefault(k))
            .OfType<PluginDescriptor>()
            .Where(p => !p.IsContractPackage)
            .Reverse()
            .ToList();
        List<PluginDescriptor> parents = [loadedPlugins[pluginKey], .. dependents];
        return dependents
            .Select(d =>
            {
                var parent = parents.FirstOrDefault(p => p.Key != d.Key && PluginGraph.Needs(d, p)) ?? parents[0];
                var role = roleCatalog.NeedsOf(d).Select(n => roleCatalog.Find(n.RoleKey)).FirstOrDefault(r => r is not null && roleCatalog.Provides(parent, r.Key));
                return new PluginDependent(d.Key, d.DisplayName, parent.Key, role?.Name);
            })
            .ToList();
    }
}
