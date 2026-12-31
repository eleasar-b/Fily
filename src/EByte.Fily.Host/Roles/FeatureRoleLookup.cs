using System.Reflection;
using EByte.Fily.Contracts.Roles;
using EByte.Splicer;

namespace EByte.Fily.Host.Roles;

/// <summary>
/// Finds the services of feature roles, such as the sign-in provider or the upload handler, for the
/// host. Feature plug-ins can be unloaded, so it looks them up on every call and never keeps them; call
/// it where the service is used, not in a constructor.
/// </summary>
internal sealed class FeatureRoleLookup
{
    private readonly IServiceProvider _serviceProvider;
    private readonly PluginHost _pluginHost;

    /// <summary>Creates the lookup.</summary>
    /// <param name="serviceProvider">The host's services; one registered there wins, as tests do.</param>
    /// <param name="pluginHost">The plug-in host.</param>
    public FeatureRoleLookup(IServiceProvider serviceProvider, PluginHost pluginHost)
    {
        _serviceProvider = serviceProvider;
        _pluginHost = pluginHost;
    }

    /// <summary>Returns the service of a feature role, if a loaded plug-in provides one.</summary>
    /// <typeparam name="TService">The role's interface.</typeparam>
    /// <returns>The service, or <see langword="null"/>.</returns>
    public TService? Find<TService>()
        where TService : class
    {
        // shortcut: the first plug-in wins for roles that several fill; several sign-in providers at once need a picker page.
        return _serviceProvider.GetService<TService>() ?? _pluginHost.GetService<TService>();
    }

    /// <summary>Returns the service of a feature role.</summary>
    /// <typeparam name="TService">The role's interface.</typeparam>
    /// <returns>The service.</returns>
    /// <exception cref="InvalidOperationException">No loaded plug-in provides the role.</exception>
    public TService Require<TService>()
        where TService : class
    {
        if (Find<TService>() is { } service)
        {
            return service;
        }

        var roleText = typeof(TService).GetCustomAttribute<FilyRoleAttribute>() is { } filyRoleAttribute
            ? $"the {filyRoleAttribute.Name} ({filyRoleAttribute.Key})"
            : typeof(TService).Name;
        throw new InvalidOperationException($"No plug-in provides {roleText}. Install one that does.");
    }

    /// <summary>
    /// Returns the key of the plug-in a service comes from, or its assembly's name for one that the
    /// host itself registers, as tests do.
    /// </summary>
    /// <param name="service">The service.</param>
    /// <returns>The key, such as <c>EByte.Fily.SignIn.Oidc</c>.</returns>
    public static string PluginKeyOf(object service)
    {
        var assembly = service.GetType().Assembly;
        return assembly.GetCustomAttribute<SplicerPluginAttribute>()?.Key ?? assembly.GetName().Name ?? "";
    }
}
