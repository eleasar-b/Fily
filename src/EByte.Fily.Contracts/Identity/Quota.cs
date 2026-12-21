namespace EByte.Fily.Contracts.Identity;

/// <summary>
/// The storage an account may use: the deployment's default, a custom number of bytes, or no limit.
/// Only <see cref="Custom"/> carries bytes, and never a negative number.
/// </summary>
public sealed record Quota
{
    private Quota(QuotaKind kind, long? bytes)
    {
        Kind = kind;
        Bytes = bytes;
    }

    /// <summary>Gets the deployment's default quota.</summary>
    public static Quota Default { get; } = new(QuotaKind.Default, null);

    /// <summary>Gets the quota of an account that may use any amount of storage.</summary>
    public static Quota NoLimit { get; } = new(QuotaKind.NoLimit, null);

    // The private init setters let EF Core fill a stored quota; nothing else can change one.

    /// <summary>Gets where the quota comes from.</summary>
    public QuotaKind Kind { get; private init; }

    /// <summary>Gets the bytes of a <see cref="QuotaKind.Custom"/> quota; <see langword="null"/> otherwise.</summary>
    public long? Bytes { get; private init; }

    /// <summary>Returns a quota an administrator set for one account.</summary>
    /// <param name="bytes">The storage the account may use, zero or more.</param>
    /// <returns>The quota.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="bytes"/> is negative.</exception>
    public static Quota Custom(long bytes)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(bytes);
        return new Quota(QuotaKind.Custom, bytes);
    }

    /// <summary>Returns the bytes the account may use.</summary>
    /// <param name="defaultQuotaBytes">The deployment's default quota; <see langword="null"/> for no limit.</param>
    /// <returns>The limit in bytes; <see langword="null"/> for no limit.</returns>
    public long? GetLimitBytes(long? defaultQuotaBytes)
    {
        return Kind switch
        {
            QuotaKind.Default => defaultQuotaBytes,
            QuotaKind.Custom => Bytes,
            QuotaKind.NoLimit => null,
            _ => throw new InvalidOperationException($"Unknown quota kind {Kind}."),
        };
    }
}
