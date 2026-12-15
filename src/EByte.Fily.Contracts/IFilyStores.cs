using EByte.Fily.Contracts.Coordination;
using EByte.Fily.Contracts.Identity;
using EByte.Fily.Contracts.Messaging;
using EByte.Fily.Contracts.Metadata;
using EByte.Fily.Contracts.Settings;
using EByte.Fily.Contracts.Storage;

namespace EByte.Fily.Contracts;

/// <summary>
/// The host's access to the stores that infrastructure plug-ins provide; plug-ins inject it. Fily
/// checks at start that each store is there exactly once, and the stores stay the same while Fily
/// runs, because infrastructure plug-ins are never unloaded.
/// </summary>
public interface IFilyStores
{
    /// <summary>Gets the metadata store.</summary>
    /// <exception cref="InvalidOperationException">The infrastructure plug-ins are not loaded yet.</exception>
    IMetadataStore Metadata { get; }

    /// <summary>Gets the store of the people who have signed in.</summary>
    /// <exception cref="InvalidOperationException">The infrastructure plug-ins are not loaded yet.</exception>
    IUserStore Users { get; }

    /// <summary>Gets the blob store.</summary>
    /// <exception cref="InvalidOperationException">The infrastructure plug-ins are not loaded yet.</exception>
    IBlobStore Blobs { get; }

    /// <summary>Gets the lease provider.</summary>
    /// <exception cref="InvalidOperationException">The infrastructure plug-ins are not loaded yet.</exception>
    ILeaseProvider Leases { get; }

    /// <summary>Gets the event bus that reaches every pod.</summary>
    /// <remarks>Its subscriptions end on their own when the plug-in that made them is unloaded.</remarks>
    /// <exception cref="InvalidOperationException">The infrastructure plug-ins are not loaded yet.</exception>
    IEventBus Events { get; }

    /// <summary>Gets the store of the values saved on the settings page.</summary>
    /// <exception cref="InvalidOperationException">The infrastructure plug-ins are not loaded yet.</exception>
    ISettingsStore Settings { get; }
}
