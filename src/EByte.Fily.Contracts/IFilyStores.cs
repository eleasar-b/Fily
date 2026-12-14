using EByte.Fily.Contracts.Coordination;
using EByte.Fily.Contracts.Identity;
using EByte.Fily.Contracts.Messaging;
using EByte.Fily.Contracts.Metadata;
using EByte.Fily.Contracts.Storage;

namespace EByte.Fily.Contracts;

/// <summary>
/// The host's access to the stores that plug-ins provide; plug-ins inject it. Every property looks
/// the store up again, so a store plug-in can be replaced at run time: use the store for the
/// current operation and never keep it in a field.
/// </summary>
public interface IFilyStores
{
    /// <summary>Gets the metadata store.</summary>
    /// <exception cref="InvalidOperationException">No plug-in provides one.</exception>
    IMetadataStore Metadata { get; }

    /// <summary>Gets the store of the people who have signed in.</summary>
    /// <exception cref="InvalidOperationException">No plug-in provides one.</exception>
    IUserStore Users { get; }

    /// <summary>Gets the blob store.</summary>
    /// <exception cref="InvalidOperationException">No plug-in provides one.</exception>
    IBlobStore Blobs { get; }

    /// <summary>Gets the lease provider.</summary>
    /// <exception cref="InvalidOperationException">No plug-in provides one.</exception>
    ILeaseProvider Leases { get; }

    /// <summary>Gets the event bus that reaches every pod.</summary>
    /// <remarks>Its subscriptions end on their own when the plug-in that made them is unloaded.</remarks>
    /// <exception cref="InvalidOperationException">No plug-in provides one.</exception>
    IEventBus Events { get; }
}
