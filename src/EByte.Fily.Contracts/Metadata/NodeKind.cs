namespace EByte.Fily.Contracts.Metadata;

/// <summary>What a node in the file tree is.</summary>
public enum NodeKind
{
    /// <summary>A folder that holds other nodes.</summary>
    Folder = 0,

    /// <summary>A file whose content is a blob.</summary>
    File = 1,
}
