namespace EByte.Fily.Contracts.Metadata;

/// <summary>What a person may do with a folder or file. Each level includes the ones below it.</summary>
public enum AccessLevel
{
    /// <summary>No access.</summary>
    None = 0,

    /// <summary>View and download.</summary>
    Read = 1,

    /// <summary>Also upload, create folders, rename, move and delete.</summary>
    Write = 2,

    /// <summary>Also create share links.</summary>
    Share = 3,

    /// <summary>Also change who has access. The owner always has it.</summary>
    Manage = 4,
}
