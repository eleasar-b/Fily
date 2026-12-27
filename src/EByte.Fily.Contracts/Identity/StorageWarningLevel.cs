namespace EByte.Fily.Contracts.Identity;

/// <summary>How close an account is to its quota; a higher level is fuller.</summary>
public enum StorageWarningLevel
{
    /// <summary>There is enough room, or no limit.</summary>
    None = 0,

    /// <summary>At least 90 % of the quota is used.</summary>
    AlmostFull = 1,

    /// <summary>The whole quota is used, or more after it was lowered.</summary>
    Full = 2,
}
