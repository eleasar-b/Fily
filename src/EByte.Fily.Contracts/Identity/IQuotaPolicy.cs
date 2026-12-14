namespace EByte.Fily.Contracts.Identity;

/// <summary>Decides how much storage an account may use. The host provides it; plug-ins inject it.</summary>
public interface IQuotaPolicy
{
    /// <summary>Returns an account's quota: its own, or the deployment's default.</summary>
    /// <param name="userAccount">The account.</param>
    /// <returns>The quota in bytes; <see langword="null"/> for no limit.</returns>
    long? GetQuotaBytes(UserAccount userAccount);
}
