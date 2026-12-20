using System.Reflection;
using EByte.Fily.Contracts.Data;
using EByte.Fily.Contracts.Data.Provider;
using EByte.Fily.Contracts.Messaging;
using EByte.Fily.Contracts.Roles;
using EByte.Fily.Host.Data;
using EByte.Fily.Host.Messaging;
using EByte.Splicer;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace EByte.Fily.Host.Roles;

/// <summary>Registers the services of the roles in the host's container.</summary>
internal static class InfrastructureServiceCollectionExtensions
{
    /// <summary>
    /// Registers the lookup of infrastructure roles, a proxy for every interface of an infrastructure role that plug-ins may
    /// see (Fily's contracts are shared, so Splicer hands them to every plug-in), and the lookup of
    /// feature roles. Interfaces with <see cref="HostOnlyAttribute"/> get no registration; the host
    /// takes them from <see cref="InfrastructureRoleLookup"/>.
    /// </summary>
    /// <param name="services">The host's services.</param>
    public static void AddFilyRoles(this IServiceCollection services)
    {
        services.AddSingleton<InfrastructureRoleLookup>();
        // Ends a plug-in's subscriptions when it is unloaded, so it takes the place of the plain proxy.
        services.AddSingleton<IEventBus>(serviceProvider =>
        {
            var infrastructureRoleLookup = serviceProvider.GetRequiredService<InfrastructureRoleLookup>();
            return new PluginEventBus(() => infrastructureRoleLookup.Get<IEventBus>());
        });
        foreach (var roleType in InfrastructureRoleLookup.RoleTypes.Where(t => t.GetCustomAttribute<HostOnlyAttribute>() is null))
        {
            services.TryAddSingleton(roleType, serviceProvider => serviceProvider.GetRequiredService<InfrastructureRoleLookup>().Proxy(roleType));
        }

        services.AddSingleton<FeatureRoleLookup>();
    }

    /// <summary>Gives each plug-in a data store of its own, bound to its key, on the database plug-in's store of all plug-ins' data.</summary>
    /// <param name="splicerOptions">Splicer's options.</param>
    /// <returns>The options, for chaining.</returns>
    public static SplicerOptions AddPluginDataStore(this SplicerOptions splicerOptions)
    {
        return splicerOptions.AddPluginService((hostServiceProvider, pluginInfo) =>
        {
            return CreatePluginDataStore(hostServiceProvider, pluginInfo.Key);
        });
    }

    /// <summary>Creates a plug-in's own data store.</summary>
    /// <param name="hostServiceProvider">The host's services.</param>
    /// <param name="pluginKey">The plug-in's key; it names the plug-in's tables.</param>
    /// <returns>The store; it keeps nothing of the plug-in.</returns>
    public static IPluginDataStore CreatePluginDataStore(IServiceProvider hostServiceProvider, string pluginKey)
    {
        var infrastructureRoleLookup = hostServiceProvider.GetRequiredService<InfrastructureRoleLookup>();
        return new PluginDataStore(pluginKey, () => infrastructureRoleLookup.Get<IPluginDataProvider>());
    }
}
