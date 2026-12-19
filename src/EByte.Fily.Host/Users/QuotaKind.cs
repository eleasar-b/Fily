namespace EByte.Fily.Host.Users;

/// <summary>Where an account's quota comes from.</summary>
internal enum QuotaKind
{
    /// <summary>The deployment's default quota.</summary>
    Default,

    /// <summary>A quota an administrator set for the account.</summary>
    Custom,

    /// <summary>No limit, set by an administrator.</summary>
    NoLimit,
}
