namespace EByte.Fily.Contracts.Identity;

/// <summary>Names that the host and sign-in providers share.</summary>
public static class IdentityDefaults
{
    /// <summary>The authentication scheme of the host's session cookie, which sign-in providers sign in to.</summary>
    public const string SessionScheme = "Fily.Session";

    /// <summary>
    /// The session claim with the person's id at the sign-in plug-in (<see cref="UserAccount.ExternalId"/>).
    /// Sign-in plug-ins put the person's details into the session under these claim names.
    /// </summary>
    public const string ExternalIdClaim = "sub";

    /// <summary>The session claim with the name to show.</summary>
    public const string NameClaim = "name";

    /// <summary>The session claim with the email address; optional.</summary>
    public const string EmailClaim = "email";

    /// <summary>The session claims with the person's groups, one claim per group.</summary>
    public const string GroupsClaim = "groups";

    /// <summary>
    /// The session claim with the key of the sign-in plug-in that started the session. The host sets
    /// it when the session starts; sign-in plug-ins leave it alone.
    /// </summary>
    public const string SignInPluginClaim = "fily_sign_in";

    /// <summary>How stale <see cref="UserAccount.LastActive"/> may get: the host updates it at most this often.</summary>
    public static readonly TimeSpan LastActivePrecision = TimeSpan.FromMinutes(5);
}
