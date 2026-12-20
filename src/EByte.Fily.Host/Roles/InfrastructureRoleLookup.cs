using System.Reflection;
using EByte.Fily.Contracts.Roles;
using EByte.Splicer;

namespace EByte.Fily.Host.Roles;

/// <summary>
/// The services of the plug-ins that fill Fily's infrastructure roles (every role that exactly one
/// plug-in fills, such as the metadata store or the blob store), for every interface of those roles.
/// They are checked and bound once, after the infrastructure plug-ins have loaded; those plug-ins are
/// never unloaded, so keeping them is safe. Until then, and for host and plug-ins alike, the host's
/// container holds proxies that forward to this lookup. <see cref="InfrastructureOverrides"/> in the
/// host's container win, which tests use to put in fakes.
/// </summary>
internal sealed class InfrastructureRoleLookup
{
    private readonly PluginHost _pluginHost;
    private readonly InfrastructureOverrides _infrastructureOverrides;
    private Dictionary<Type, object>? _services;

    /// <summary>Creates the lookup; it is usable once <see cref="Bind"/> has run.</summary>
    /// <param name="pluginHost">The plug-in host.</param>
    /// <param name="infrastructureOverrides">Services that tests put in place of the plug-ins' ones.</param>
    public InfrastructureRoleLookup(PluginHost pluginHost, InfrastructureOverrides? infrastructureOverrides = null)
    {
        _pluginHost = pluginHost;
        _infrastructureOverrides = infrastructureOverrides ?? new InfrastructureOverrides();
    }

    /// <summary>
    /// Gets the interfaces of Fily's infrastructure roles that a plug-in provides; interfaces with
    /// <see cref="ProvidedByHostAttribute"/> are left out, since the host builds them itself.
    /// </summary>
    public static IReadOnlyList<Type> RoleTypes { get; } = ReadRoleTypes();

    /// <summary>Returns the bound service of an interface of an infrastructure role.</summary>
    /// <typeparam name="TService">One of <see cref="RoleTypes"/>.</typeparam>
    /// <returns>The plug-in's service.</returns>
    /// <exception cref="InvalidOperationException">The roles are not bound yet.</exception>
    public TService Get<TService>()
        where TService : class
    {
        return (TService)Get(typeof(TService));
    }

    /// <summary>Returns the bound service of an interface of an infrastructure role.</summary>
    /// <param name="serviceType">One of <see cref="RoleTypes"/>.</param>
    /// <returns>The plug-in's service.</returns>
    /// <exception cref="InvalidOperationException">The roles are not bound yet, or the interface is none of <see cref="RoleTypes"/>.</exception>
    public object Get(Type serviceType)
    {
        var services = _services ?? throw new InvalidOperationException("The infrastructure plug-ins are not loaded yet.");
        return services.GetValueOrDefault(serviceType)
            ?? throw new InvalidOperationException($"{serviceType.Name} is no interface of an infrastructure role.");
    }

    /// <summary>Returns a proxy that forwards to the bound service, so it can be handed out before the roles are bound.</summary>
    /// <param name="serviceType">One of <see cref="RoleTypes"/>.</param>
    /// <returns>The proxy, which implements <paramref name="serviceType"/>.</returns>
    public object Proxy(Type serviceType)
    {
        return LazyRoleProxy.Create(serviceType, () => Get(serviceType));
    }

    /// <summary>
    /// Binds the services of the plug-ins chosen for the infrastructure roles for the host's lifetime.
    /// Runs after the infrastructure plug-ins have loaded and before the other plug-ins load.
    /// </summary>
    /// <param name="roleSelection">Which plug-in fills each role.</param>
    /// <exception cref="InvalidOperationException">A role has no plug-in, no choice among several, or its plug-in is not loaded or lacks a service; the message lists every problem.</exception>
    public void Bind(RoleSelection roleSelection)
    {
        var problems = new List<string>();
        var services = new Dictionary<Type, object>();
        foreach (var roleType in RoleTypes)
        {
            if ((_infrastructureOverrides.Find(roleType) ?? BindRoleType(roleType, roleSelection, problems)) is { } service)
            {
                services[roleType] = service;
            }
        }

        // The choices also cover roles that plug-ins define; a wrong or missing choice there stops the start too.
        if (problems.Count > 0 || roleSelection.Problems.Count > 0)
        {
            throw new InvalidOperationException("Fily cannot start: " + string.Join(" ", roleSelection.Problems.Concat(problems).Distinct()));
        }

        _services = services;
    }

    private object? BindRoleType(Type roleType, RoleSelection roleSelection, List<string> problems)
    {
        var filyRoleAttribute = roleType.GetCustomAttribute<FilyRoleAttribute>()!;
        var roleText = $"{filyRoleAttribute.Name} ({filyRoleAttribute.Key})";
        var pluginKey = roleSelection.Selected(filyRoleAttribute.Key);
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

        var service = _pluginHost.GetPluginServices(pluginKey).GetService(roleType);
        if (service is null)
        {
            problems.Add($"{pluginKey} registers no {roleType.Name} for the {roleText}.");
        }

        return service;
    }

    private static List<Type> ReadRoleTypes()
    {
        // Every role of Fily's that exactly one plug-in fills is an infrastructure role.
        return typeof(FilyRoleAttribute).Assembly.GetExportedTypes()
            .Where(t => t.IsInterface
                && t.GetCustomAttribute<FilyRoleAttribute>() is { Cardinality: RoleCardinality.ExactlyOne }
                && t.GetCustomAttribute<ProvidedByHostAttribute>() is null)
            .OrderBy(t => t.FullName, StringComparer.Ordinal)
            .ToList();
    }
}
