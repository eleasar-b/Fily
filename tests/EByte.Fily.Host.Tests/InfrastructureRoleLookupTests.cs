using EByte.Fily.Contracts.Coordination;
using EByte.Fily.Contracts.Data;
using EByte.Fily.Contracts.Data.Provider;
using EByte.Fily.Contracts.DataProtection;
using EByte.Fily.Contracts.Identity;
using EByte.Fily.Contracts.Messaging;
using EByte.Fily.Contracts.Metadata;
using EByte.Fily.Contracts.Plugins;
using EByte.Fily.Contracts.Storage;
using EByte.Fily.Host.Roles;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace EByte.Fily.Host.Tests;

/// <summary>Tests of the binding of the infrastructure roles, which the host reads from the roles' interfaces.</summary>
public sealed class InfrastructureRoleLookupTests
{
    /// <summary>Every interface of a role that exactly one plug-in fills is bound, except those the host provides itself.</summary>
    [Fact]
    public void BindsEveryInterfaceOfTheInfrastructureRoles()
    {
        Type[] expected =
        [
            typeof(IBlobStore), typeof(IDataProtectionKeyStore), typeof(IEventBus), typeof(ILeaseProvider),
            typeof(IMetadataStore), typeof(IPluginDataProvider), typeof(IPluginStateStore), typeof(IUserStore),
        ];

        Assert.Equal(expected.OrderBy(t => t.FullName, StringComparer.Ordinal), InfrastructureRoleLookup.RoleTypes);
        Assert.DoesNotContain(typeof(IPluginDataStore), InfrastructureRoleLookup.RoleTypes);
    }

    /// <summary>
    /// Plug-ins see the host's services of Fily's contracts, so host-only interfaces must not be there,
    /// while the others are, as proxies to the bound plug-in.
    /// </summary>
    [Fact]
    public void RegistersProxiesOnlyForInterfacesPluginsMaySee()
    {
        using var filyTestServer = new FilyTestServer();
        var serviceProvider = filyTestServer.Services;

        Assert.Null(serviceProvider.GetService<IPluginStateStore>());
        Assert.Null(serviceProvider.GetService<IPluginDataProvider>());
        Assert.Null(serviceProvider.GetService<IDataProtectionKeyStore>());
        var infrastructureRoleLookup = serviceProvider.GetRequiredService<InfrastructureRoleLookup>();
        Assert.Same(filyTestServer.PluginStateStore, infrastructureRoleLookup.Get<IPluginStateStore>());
        var metadataStore = serviceProvider.GetRequiredService<IMetadataStore>();
        Assert.IsAssignableFrom<LazyRoleProxy>(metadataStore);
        Assert.Same(filyTestServer.MetadataStore, infrastructureRoleLookup.Get<IMetadataStore>());
    }
}
