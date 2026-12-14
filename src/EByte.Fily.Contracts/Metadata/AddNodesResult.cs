namespace EByte.Fily.Contracts.Metadata;

/// <summary>The outcome of <see cref="IMetadataStore.TryAddNodesAsync"/>.</summary>
public enum AddNodesResult
{
    /// <summary>The nodes were added.</summary>
    Added,

    /// <summary>The first node's folder already holds a node with its name; nothing was added.</summary>
    NameTaken,

    /// <summary>The nodes do not fit into their owner's quota; nothing was added.</summary>
    QuotaExceeded,
}
