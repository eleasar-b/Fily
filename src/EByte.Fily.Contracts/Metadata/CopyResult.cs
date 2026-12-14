namespace EByte.Fily.Contracts.Metadata;

/// <summary>The outcome of <see cref="IMetadataStore.TryCopySubtreeAsync"/>.</summary>
public enum CopyResult
{
    /// <summary>The copy was added.</summary>
    Copied,

    /// <summary>The target folder already holds a node with the copy's name; nothing was added.</summary>
    NameTaken,

    /// <summary>The copy does not fit into the quota of the target's owner; nothing was added.</summary>
    QuotaExceeded,

    /// <summary>The copy would have more nodes than allowed; nothing was added.</summary>
    TooLarge,
}
