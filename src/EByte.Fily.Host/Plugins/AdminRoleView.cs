using EByte.Fily.Contracts.Roles;
using EByte.Fily.Host.Roles;
using EByte.Splicer;

namespace EByte.Fily.Host.Plugins;

/// <summary>Builds what the plug-ins page shows about roles and a plug-in's technical details.</summary>
internal static class AdminRoleView
{
    /// <summary>Lists the roles with the plug-ins that provide and need them.</summary>
    /// <param name="roleCatalog">The roles.</param>
    /// <param name="roleSelection">Which plug-in fills each role that exactly one fills.</param>
    /// <param name="plugins">The installed plug-ins, without contract packages.</param>
    /// <param name="isLoaded">Whether a plug-in runs on this instance.</param>
    /// <param name="hostServices">The host's own services, which may fill Fily's roles in tests.</param>
    /// <returns>The roles, Fily's own first.</returns>
    public static List<AdminRole> Roles(RoleCatalog roleCatalog, RoleSelection roleSelection, IReadOnlyList<PluginDescriptor> plugins, Func<string, bool> isLoaded, IServiceProvider hostServices)
    {
        var names = plugins.ToDictionary(p => p.Key, p => p.DisplayName, StringComparer.OrdinalIgnoreCase);
        return roleCatalog.Roles
            .Select(r =>
            {
                var providers = plugins.Where(p => roleCatalog.Provides(p, r.Key)).Select(p => Provider(r, p, roleSelection, isLoaded)).ToList();
                var needers = plugins
                    .Select(p => (Plugin: p, Need: roleCatalog.NeedsOf(p).FirstOrDefault(n => n.RoleKey == r.Key)))
                    .Where(x => x.Need is not null)
                    .Select(x => new AdminRoleNeeder(x.Plugin.Key, x.Plugin.DisplayName, x.Need!.Kind))
                    .ToList();
                var needed = (r.DefinedBy is null && r.NeedsProvider) || needers.Any(n => n.Kind == ServiceDependencyKind.Required);
                var hostProvides = !providers.Any(p => p.Active) && RoleGuard.HostProvides(r, hostServices);
                var missing = needed && !providers.Any(p => p.Active) && !hostProvides;
                if (hostProvides)
                {
                    providers.Add(new AdminRoleProvider("Fily", "Fily", Active: true, Note: null));
                }
                return new AdminRole(
                    r.Key,
                    r.Name,
                    r.Cardinality,
                    r.Description,
                    r.DefinedBy is { } definedBy ? new PluginReference(definedBy, names.GetValueOrDefault(definedBy, definedBy)) : null,
                    providers,
                    needers,
                    missing);
            })
            .ToList();
    }

    /// <summary>Lists the roles a plug-in provides.</summary>
    /// <param name="roleCatalog">The roles.</param>
    /// <param name="pluginDescriptor">The plug-in.</param>
    /// <returns>The roles.</returns>
    public static List<AdminRoleReference> Provides(RoleCatalog roleCatalog, PluginDescriptor pluginDescriptor)
    {
        return roleCatalog.ProvidesOf(pluginDescriptor)
            .Select(roleCatalog.Find)
            .OfType<RoleDefinition>()
            .Select(r => new AdminRoleReference(r.Key, r.Name, r.Cardinality))
            .ToList();
    }

    /// <summary>Lists the roles a plug-in needs, with the plug-ins that fill them now.</summary>
    /// <param name="roleCatalog">The roles.</param>
    /// <param name="pluginDescriptor">The plug-in.</param>
    /// <param name="plugins">The installed plug-ins, without contract packages.</param>
    /// <param name="isLoaded">Whether a plug-in runs on this instance.</param>
    /// <param name="hostServices">The host's services, which may fill a Fily role themselves.</param>
    /// <returns>The roles.</returns>
    public static List<AdminRoleNeed> Needs(RoleCatalog roleCatalog, PluginDescriptor pluginDescriptor, IReadOnlyList<PluginDescriptor> plugins, Func<string, bool> isLoaded, IServiceProvider hostServices)
    {
        return roleCatalog.NeedsOf(pluginDescriptor)
            .Select(n => (Need: n, Role: roleCatalog.Find(n.RoleKey)))
            .Where(x => x.Role is not null)
            .Select(x => new AdminRoleNeed(
                x.Role!.Key,
                x.Role.Name,
                x.Role.Cardinality,
                x.Need.Kind,
                ProvidersOf(x.Role, roleCatalog, plugins, isLoaded, hostServices)))
            .ToList();
    }

    /// <summary>Reads a plug-in's technical details.</summary>
    /// <param name="pluginDescriptor">The plug-in.</param>
    /// <param name="plugins">Every installed plug-in, contract packages included, to tell other plug-ins' contracts apart.</param>
    /// <returns>The details.</returns>
    public static AdminPluginTechnical Technical(PluginDescriptor pluginDescriptor, IReadOnlyList<PluginDescriptor> plugins)
    {
        var contractsAssembly = typeof(FilyRoleAttribute).Assembly.GetName().Name!;
        var otherContracts = plugins.Where(p => p.Key != pluginDescriptor.Key).SelectMany(p => p.Exports).Select(e => e.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return new AdminPluginTechnical(
            pluginDescriptor.Directory,
            pluginDescriptor.AssemblyPath is { } assemblyPath ? Path.GetFileName(assemblyPath) : null,
            TargetFramework(pluginDescriptor),
            pluginDescriptor.Exports.Select(Contract).ToList(),
            pluginDescriptor.References
                .Where(r => string.Equals(r.Name, contractsAssembly, StringComparison.OrdinalIgnoreCase) || otherContracts.Contains(r.Name))
                .OrderBy(r => r.Name, StringComparer.OrdinalIgnoreCase)
                .Select(Contract)
                .ToList());
    }

    // Without a plug-in for it, the host may fill a Fily role itself (tests replace the stores this way).
    private static List<PluginReference> ProvidersOf(RoleDefinition roleDefinition, RoleCatalog roleCatalog, IReadOnlyList<PluginDescriptor> plugins, Func<string, bool> isLoaded, IServiceProvider hostServices)
    {
        var providers = plugins.Where(p => isLoaded(p.Key) && roleCatalog.Provides(p, roleDefinition.Key)).Select(p => new PluginReference(p.Key, p.DisplayName)).ToList();
        return providers.Count == 0 && RoleGuard.HostProvides(roleDefinition, hostServices) ? [new PluginReference("Fily", "Fily")] : providers;
    }

    private static AdminRoleProvider Provider(RoleDefinition roleDefinition, PluginDescriptor pluginDescriptor, RoleSelection roleSelection, Func<string, bool> isLoaded)
    {
        var active = isLoaded(pluginDescriptor.Key);
        string? note = null;
        if (roleDefinition.Cardinality == RoleCardinality.ExactlyOne && roleSelection.Selected(roleDefinition.Key) is { } selected)
        {
            note = !string.Equals(selected, pluginDescriptor.Key, StringComparison.OrdinalIgnoreCase)
                ? roleSelection.InactiveReason(pluginDescriptor.Key)
                : null;
            active &= string.Equals(selected, pluginDescriptor.Key, StringComparison.OrdinalIgnoreCase);
        }

        return new AdminRoleProvider(pluginDescriptor.Key, pluginDescriptor.DisplayName, active, note);
    }

    private static AdminContract Contract(AssemblyIdentity assemblyIdentity)
    {
        return new AdminContract(assemblyIdentity.Name, assemblyIdentity.Version.ToString(3));
    }

    /// <summary>Turns <c>.NETCoreApp,Version=v11.0</c> into <c>.NET 11</c>.</summary>
    private static string? TargetFramework(PluginDescriptor pluginDescriptor)
    {
        var value = pluginDescriptor.AssemblyAttributes.FirstOrDefault(a => a.TypeName == "System.Runtime.Versioning.TargetFrameworkAttribute")?.Arguments is [string argument, ..] ? argument : null;
        var version = value?.Split("Version=v", 2) is [".NETCoreApp,", var number] && Version.TryParse(number, out var parsed) ? parsed : null;
        return version is null ? value : version.Minor == 0 ? $".NET {version.Major}" : $".NET {version.Major}.{version.Minor}";
    }
}
