namespace EByte.Fily.Host.Users;

/// <summary>Which accounts the administration's user list shows.</summary>
internal enum UserSegment
{
    /// <summary>Every account.</summary>
    All,

    /// <summary>Administrators.</summary>
    Admins,

    /// <summary>Accounts that use at least 90% of their quota.</summary>
    NearQuota,

    /// <summary>Disabled accounts.</summary>
    Disabled,
}
