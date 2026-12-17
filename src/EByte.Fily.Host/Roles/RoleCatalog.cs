using System.Reflection;
using EByte.Fily.Contracts.Roles;
using EByte.Splicer;

namespace EByte.Fily.Host.Roles;

/// <summary>
/// The roles of an installation and which plug-ins provide and need them, read from the plug-ins'
/// files without loading them: Fily's own roles from its contracts, the others from the contracts that
/// plug-ins bring.
/// </summary>
internal sealed class RoleCatalog
{
    // The order the plug-ins page lists Fily's roles in: what Fily needs to start first.
    private static readonly string[] _filyRoleOrder = ["Fily.MetadataStore", "Fily.EventBus", "Fily.PluginData", "Fily.BlobStore", "Fily.SignIn", "Fily.Search"];
    private static readonly IReadOnlyList<RoleDefinition> _filyRoles = ReadFilyRoles();

    private readonly Dictionary<TypeIdentity, RoleDefinition> _rolesByType;

    private RoleCatalog(IReadOnlyList<RoleDefinition> roles)
    {
        Roles = roles;
        _rolesByType = roles.SelectMany(r => r.Types.Select(t => (Type: t, Role: r))).ToDictionary(x => x.Type, x => x.Role);
    }

    /// <summary>Gets every role: Fily's own first, then those plug-ins define, by key.</summary>
    public IReadOnlyList<RoleDefinition> Roles { get; }

    /// <summary>Reads the roles of the installed plug-ins.</summary>
    /// <param name="plugins">Every installed plug-in, contract packages included, since they may define roles.</param>
    /// <returns>The catalog.</returns>
    public static RoleCatalog Build(IEnumerable<PluginDescriptor> plugins)
    {
        var roles = _filyRoles.ToDictionary(r => r.Key, StringComparer.OrdinalIgnoreCase);
        foreach (var pluginDescriptor in plugins)
        {
            foreach (var contractTypeData in pluginDescriptor.ContractTypes)
            {
                if (contractTypeData.Attributes.FirstOrDefault(a => a.TypeName == typeof(FilyRoleAttribute).FullName) is not { Arguments: [string key, string name, int cardinality] } roleAttribute)
                {
                    continue;
                }

                if (roles.TryGetValue(key, out var known))
                {
                    // A second interface with the same key adds to the role; one from another plug-in, or one of Fily's keys, is ignored.
                    if (known.DefinedBy is { } definedBy && string.Equals(definedBy, pluginDescriptor.Key, StringComparison.OrdinalIgnoreCase))
                    {
                        roles[key] = known with { Types = [.. known.Types, contractTypeData.Type] };
                    }

                    continue;
                }

                roles[key] = new RoleDefinition(
                    key,
                    name,
                    (RoleCardinality)cardinality,
                    roleAttribute.NamedArguments.GetValueOrDefault(nameof(FilyRoleAttribute.Description)) as string,
                    pluginDescriptor.Key,
                    [contractTypeData.Type]);
            }
        }

        return new RoleCatalog([
            .. _filyRoles,
            .. roles.Values.Where(r => r.DefinedBy is not null).OrderBy(r => r.Key, StringComparer.OrdinalIgnoreCase),
        ]);
    }

    /// <summary>Finds a role by its key.</summary>
    /// <param name="roleKey">The role's key.</param>
    /// <returns>The role, or <see langword="null"/>.</returns>
    public RoleDefinition? Find(string roleKey)
    {
        return Roles.FirstOrDefault(r => string.Equals(r.Key, roleKey, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Returns Fily's role that an interface carries.</summary>
    /// <typeparam name="TService">A contract interface with <see cref="FilyRoleAttribute"/>.</typeparam>
    /// <returns>The role.</returns>
    public static RoleDefinition FilyRoleOf<TService>()
    {
        var typeIdentity = new TypeIdentity(typeof(TService).Assembly.GetName().Name!, typeof(TService).FullName!);
        return _filyRoles.First(r => r.Types.Contains(typeIdentity));
    }

    /// <summary>Returns the roles a plug-in provides.</summary>
    /// <param name="pluginDescriptor">The plug-in.</param>
    /// <returns>The roles' keys.</returns>
    public IReadOnlyList<string> ProvidesOf(PluginDescriptor pluginDescriptor)
    {
        return pluginDescriptor.ImplementedInterfaces
            .Select(t => _rolesByType.GetValueOrDefault(t)?.Key)
            .OfType<string>()
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    /// <summary>Returns the roles a plug-in needs, without those it provides itself.</summary>
    /// <param name="pluginDescriptor">The plug-in.</param>
    /// <returns>The roles, each once with its strictest use.</returns>
    public IReadOnlyList<RoleNeed> NeedsOf(PluginDescriptor pluginDescriptor)
    {
        var provides = ProvidesOf(pluginDescriptor);
        return pluginDescriptor.ServiceDependencies
            .Select(d => (Role: _rolesByType.GetValueOrDefault(d.Type), d.Kind))
            .Where(x => x.Role is not null && !provides.Contains(x.Role.Key, StringComparer.OrdinalIgnoreCase))
            .GroupBy(x => x.Role!.Key, StringComparer.OrdinalIgnoreCase)
            .Select(g => new RoleNeed(g.Key, g.Min(x => x.Kind)))
            .ToList();
    }

    /// <summary>Returns whether a plug-in provides a role.</summary>
    /// <param name="pluginDescriptor">The plug-in.</param>
    /// <param name="roleKey">The role's key.</param>
    /// <returns><see langword="true"/> if one of its classes implements an interface of the role.</returns>
    public bool Provides(PluginDescriptor pluginDescriptor, string roleKey)
    {
        return ProvidesOf(pluginDescriptor).Contains(roleKey, StringComparer.OrdinalIgnoreCase);
    }

    private static List<RoleDefinition> ReadFilyRoles()
    {
        var assembly = typeof(FilyRoleAttribute).Assembly;
        var assemblyName = assembly.GetName().Name!;
        return assembly.GetExportedTypes()
            .Where(t => t.IsInterface && t.GetCustomAttribute<FilyRoleAttribute>() is not null)
            .GroupBy(t => t.GetCustomAttribute<FilyRoleAttribute>()!.Key)
            .Select(g =>
            {
                var filyRoleAttribute = g.Select(t => t.GetCustomAttribute<FilyRoleAttribute>()!).OrderBy(a => a.Description is null).First();
                return new RoleDefinition(
                    g.Key,
                    filyRoleAttribute.Name,
                    filyRoleAttribute.Cardinality,
                    filyRoleAttribute.Description,
                    null,
                    g.Select(t => new TypeIdentity(assemblyName, t.FullName!)).ToList());
            })
            .OrderBy(r => Array.IndexOf(_filyRoleOrder, r.Key) is var index and >= 0 ? index : int.MaxValue)
            .ThenBy(r => r.Key, StringComparer.Ordinal)
            .ToList();
    }
}
