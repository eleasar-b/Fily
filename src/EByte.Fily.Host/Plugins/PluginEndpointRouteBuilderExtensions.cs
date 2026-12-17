using EByte.Fily.Contracts;
using EByte.Fily.Contracts.Identity;
using EByte.Fily.Contracts.Plugins;
using EByte.Fily.Host.Hosting;
using EByte.Fily.Host.Roles;
using EByte.Fily.Host.Settings;
using EByte.Splicer;

namespace EByte.Fily.Host.Plugins;

/// <summary>Maps the plug-ins page's API: the installed plug-ins and loading, unloading and reloading them on every instance.</summary>
internal static class PluginEndpointRouteBuilderExtensions
{
    private const string Prefix = "/api/admin/plugins";

    /// <summary>
    /// Maps, for administrators only, <c>GET /api/admin/plugins</c> and
    /// <c>POST /api/admin/plugins/{id}/unload</c>, <c>/load</c> and <c>/reload</c>. A change is saved
    /// and sent to every instance; it answers 202 before the instances have applied it.
    /// </summary>
    /// <param name="endpoints">The application's endpoint route builder.</param>
    public static void MapPlugins(this IEndpointRouteBuilder endpoints)
    {
        var admin = endpoints.MapGroup(Prefix).AddEndpointFilter(async (endpointFilterInvocationContext, next) =>
        {
            return endpointFilterInvocationContext.HttpContext.GetUserAccount().IsAdmin
                ? await next(endpointFilterInvocationContext)
                : Results.StatusCode(StatusCodes.Status403Forbidden);
        });

        admin.MapGet("", async (PluginManager pluginManager, PluginHost pluginHost, FilyStores filyStores, SettingsLayer settingsLayer, TimeProvider timeProvider, CancellationToken cancellationToken) =>
        {
            var allPlugins = pluginManager.InspectWithContracts();
            var plugins = allPlugins.Where(p => !p.IsContractPackage).ToList();
            var (roleCatalog, roleSelection) = pluginManager.ReadRoles();
            var hostServices = endpoints.ServiceProvider;
            var loadedPlugins = plugins.Where(p => pluginHost.IsLoaded(p.Key)).ToList();
            var desiredStates = (await filyStores.PluginStates.GetDesiredStatesAsync(cancellationToken)).ToDictionary(d => d.PluginId);
            var reports = await filyStores.PluginStates.GetReportsAsync(timeProvider.GetUtcNow() - PluginManager.ReportLifetime, cancellationToken);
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
                            .Select(r => new AdminPluginInstance(r.Instance, r.State!.State, r.State.Error, r.State.Generation, r.State.LoadedSince))
                            .ToList(),
                        roleSelection.InactiveReason(p.Key),
                        AdminRoleView.Provides(roleCatalog, p),
                        AdminRoleView.Needs(roleCatalog, p, plugins, pluginHost.IsLoaded, hostServices),
                        AdminRoleView.Technical(p, allPlugins));
                })
                .OrderBy(p => p.Stage)
                .ThenBy(p => p.Name, StringComparer.CurrentCultureIgnoreCase)
                .ToList();
        });

        admin.MapGet("/roles", (PluginManager pluginManager, PluginHost pluginHost) =>
        {
            var (roleCatalog, roleSelection) = pluginManager.ReadRoles();
            return AdminRoleView.Roles(roleCatalog, roleSelection, pluginManager.Inspect(), pluginHost.IsLoaded, endpoints.ServiceProvider);
        });

        admin.MapPost("/{id:guid}/unload", async (Guid id, HttpContext httpContext, PluginManager pluginManager, PluginHost pluginHost, FilyStores filyStores, CancellationToken cancellationToken) =>
        {
            var unloading = await UnloadingAsync(pluginManager, filyStores, cancellationToken);
            var (roleCatalog, _) = pluginManager.ReadRoles();
            var loadedPlugins = pluginManager.Inspect().Where(p => pluginHost.IsLoaded(p.Key)).ToList();
            return await ChangeAsync(id, loaded: false, reload: false, httpContext, pluginManager, filyStores, pluginDescriptor =>
            {
                return pluginHost.IsLoaded(pluginDescriptor.Key)
                    ? RoleGuard.UnloadBlockedReason(roleCatalog, loadedPlugins, [pluginDescriptor.Key, .. pluginHost.GetDependents(pluginDescriptor.Key), .. unloading], endpoints.ServiceProvider)
                    : null;
            }, cancellationToken);
        });

        admin.MapPost("/{id:guid}/load", (Guid id, HttpContext httpContext, PluginManager pluginManager, FilyStores filyStores, CancellationToken cancellationToken) =>
        {
            return ChangeAsync(id, loaded: true, reload: false, httpContext, pluginManager, filyStores, null, cancellationToken);
        });

        admin.MapPost("/{id:guid}/reload", (Guid id, HttpContext httpContext, PluginManager pluginManager, FilyStores filyStores, CancellationToken cancellationToken) =>
        {
            return ChangeAsync(id, loaded: true, reload: true, httpContext, pluginManager, filyStores, null, cancellationToken);
        });
    }

    private static async Task<IResult> ChangeAsync(
        Guid id,
        bool loaded,
        bool reload,
        HttpContext httpContext,
        PluginManager pluginManager,
        FilyStores filyStores,
        Func<PluginDescriptor, string?>? check,
        CancellationToken cancellationToken)
    {
        var plugins = pluginManager.Inspect();
        var pluginDescriptor = plugins.FirstOrDefault(p => p.Id == id);
        if (pluginDescriptor is null)
        {
            return Results.NotFound();
        }

        if (PluginHostExtensions.IsInfrastructure(pluginDescriptor))
        {
            return Conflict("Infrastructure plug-ins are always loaded; a new version needs a restart.");
        }

        if (pluginManager.IsSwitchedOffByDeployment(pluginDescriptor.Key))
        {
            return Conflict($"The deployment switches this plug-in off with {PluginManager.DisabledKey.Replace(":", "__", StringComparison.Ordinal)}.");
        }

        var (_, roleSelection) = pluginManager.ReadRoles();
        if (roleSelection.InactiveReason(pluginDescriptor.Key) is { } inactiveReason)
        {
            return Conflict(inactiveReason);
        }

        if (loaded)
        {
            var desiredStates = (await filyStores.PluginStates.GetDesiredStatesAsync(cancellationToken)).ToDictionary(d => d.PluginId);
            if (reload && desiredStates.TryGetValue(id, out var desiredState) && !desiredState.Loaded)
            {
                return Conflict("The plug-in is unloaded; load it instead.");
            }

            // Asked without the plug-in itself, which is about to be switched on.
            var features = plugins.Where(p => !PluginHostExtensions.IsInfrastructure(p)).ToList();
            var blockedBy = pluginManager.Blocked(features, desiredStates.Where(d => d.Key != id).ToDictionary(), roleSelection).GetValueOrDefault(id);
            if (blockedBy is { Count: > 0 })
            {
                return Conflict($"The plug-in needs {string.Join(", ", features.Where(f => blockedBy.Contains(f.Id)).Select(f => f.DisplayName))}; load that first.");
            }
        }

        if (check?.Invoke(pluginDescriptor) is { } reason)
        {
            return Conflict(reason);
        }

        await filyStores.PluginStates.SetDesiredStateAsync(id, loaded, reload, httpContext.GetUserAccount().Name, cancellationToken);
        try
        {
            await filyStores.Events.PublishAsync(PluginManager.ChangedTopic, "{}", cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            PluginsLog.PublishFailed(httpContext.RequestServices.GetRequiredService<ILogger<PluginManager>>(), ex);
            pluginManager.RequestApply();
        }

        return Results.Accepted();
    }

    // Plug-ins already switched off but maybe not yet unloaded here: a second unload right after the
    // first must not take the last sign-in plug-in with it.
    private static async Task<List<string>> UnloadingAsync(PluginManager pluginManager, FilyStores filyStores, CancellationToken cancellationToken)
    {
        var switchedOff = (await filyStores.PluginStates.GetDesiredStatesAsync(cancellationToken)).Where(d => !d.Loaded).Select(d => d.PluginId).ToHashSet();
        return pluginManager.Inspect().Where(p => switchedOff.Contains(p.Id)).Select(p => p.Key).ToList();
    }

    private static IResult Conflict(string detail)
    {
        return Results.Problem(detail, statusCode: StatusCodes.Status409Conflict);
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
