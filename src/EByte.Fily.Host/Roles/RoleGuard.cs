using EByte.Fily.Contracts.Roles;
using EByte.Splicer;

namespace EByte.Fily.Host.Roles;

/// <summary>Refuses unloads that would leave a needed role without a plug-in.</summary>
internal static class RoleGuard
{
    /// <summary>
    /// Returns why plug-ins must not be unloaded: a role that needs at least one plug-in would lose its
    /// last loaded one, while Fily (for its own roles) or a plug-in that stays loaded needs it.
    /// </summary>
    /// <param name="roleCatalog">The roles.</param>
    /// <param name="loaded">The plug-ins loaded on this instance.</param>
    /// <param name="unloading">The keys of the plug-ins that would be unloaded, with their dependents and pending unloads.</param>
    /// <param name="hostServices">The host's own services; a service registered there, as tests do, fills its role too.</param>
    /// <returns>The reason, or <see langword="null"/> if the unload may go ahead.</returns>
    public static string? UnloadBlockedReason(RoleCatalog roleCatalog, IReadOnlyList<PluginDescriptor> loaded, IReadOnlyCollection<string> unloading, IServiceProvider hostServices)
    {
        var staying = loaded.Where(p => !unloading.Contains(p.Key, StringComparer.OrdinalIgnoreCase)).ToList();
        foreach (var roleDefinition in roleCatalog.Roles.Where(r => r.NeedsProvider))
        {
            var providers = loaded.Where(p => roleCatalog.Provides(p, roleDefinition.Key)).ToList();
            if (providers.Count == 0 || staying.Any(p => roleCatalog.Provides(p, roleDefinition.Key)) || HostProvides(roleDefinition, hostServices))
            {
                continue;
            }

            if (roleDefinition.DefinedBy is null)
            {
                return providers.Count == 1
                    ? $"The only plug-in for {roleDefinition.Name}, which needs at least one. Load another {roleDefinition.Name.ToLowerInvariant()} plug-in first."
                    : $"The last plug-ins for {roleDefinition.Name}, which needs at least one. Load another {roleDefinition.Name.ToLowerInvariant()} plug-in first.";
            }

            var needers = staying.Where(p => roleCatalog.NeedsOf(p).Any(n => n.Kind == ServiceDependencyKind.Required && n.RoleKey == roleDefinition.Key)).ToList();
            if (needers.Count > 0)
            {
                return $"{string.Join(", ", needers.Select(p => p.DisplayName))} {(needers.Count == 1 ? "needs" : "need")} the role {roleDefinition.Name}, and no other plug-in provides it. Load another one first.";
            }
        }

        return null;
    }

    /// <summary>
    /// Returns whether the host's own container fills one of Fily's roles: the infrastructure roles,
    /// which the host binds, or a service tests register.
    /// </summary>
    /// <param name="roleDefinition">The role.</param>
    /// <param name="hostServices">The host's services.</param>
    /// <returns><see langword="true"/> if the host has a service of one of the role's interfaces.</returns>
    public static bool HostProvides(RoleDefinition roleDefinition, IServiceProvider hostServices)
    {
        var contracts = typeof(FilyRoleAttribute).Assembly;
        return roleDefinition.DefinedBy is null
            && roleDefinition.Types.Any(t => contracts.GetType(t.FullName) is { } type && hostServices.GetService(type) is not null);
    }
}
