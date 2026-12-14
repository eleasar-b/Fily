namespace EByte.Fily.Contracts.Metadata;

/// <summary>The outcome of <see cref="IMetadataStore.TryMoveNodeAsync"/>.</summary>
public enum MoveResult
{
    /// <summary>The node has its new folder and name.</summary>
    Moved,

    /// <summary>The target folder already holds a node with the name; nothing changed.</summary>
    NameTaken,

    /// <summary>The target folder is the node itself, lies below it, or is in another owner's space; nothing changed.</summary>
    Refused,
}
