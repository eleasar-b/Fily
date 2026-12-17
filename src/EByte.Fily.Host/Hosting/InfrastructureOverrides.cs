using EByte.Fily.Contracts.Coordination;
using EByte.Fily.Contracts.Data.Provider;
using EByte.Fily.Contracts.Identity;
using EByte.Fily.Contracts.Messaging;
using EByte.Fily.Contracts.Metadata;
using EByte.Fily.Contracts.Plugins;
using EByte.Fily.Contracts.Storage;
using Microsoft.AspNetCore.DataProtection.Repositories;

namespace EByte.Fily.Host.Hosting;

/// <summary>
/// Services that take the place of the infrastructure plug-ins' services, for tests: registered in the
/// host's container, each one set wins over the plug-in bound to its role.
/// </summary>
internal sealed class InfrastructureOverrides
{
    /// <summary>Gets the metadata store to use.</summary>
    public IMetadataStore? MetadataStore { get; init; }

    /// <summary>Gets the user store to use.</summary>
    public IUserStore? UserStore { get; init; }

    /// <summary>Gets the lease provider to use.</summary>
    public ILeaseProvider? LeaseProvider { get; init; }

    /// <summary>Gets the Data Protection key store to use.</summary>
    public IXmlRepository? DataProtectionKeys { get; init; }

    /// <summary>Gets the event bus to use.</summary>
    public IEventBus? EventBus { get; init; }

    /// <summary>Gets the plug-in state store to use.</summary>
    public IPluginStateStore? PluginStateStore { get; init; }

    /// <summary>Gets the plug-in data provider to use.</summary>
    public IPluginDataProvider? PluginDataProvider { get; init; }

    /// <summary>Gets the blob store to use.</summary>
    public IBlobStore? BlobStore { get; init; }
}
