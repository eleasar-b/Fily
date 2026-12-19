namespace EByte.Fily.Contracts.Identity;

/// <summary>
/// The claim types of a Fily session. Sign-in plug-ins put the person's details into the session
/// under these names; the host reads them to find or create the account.
/// </summary>
public static class FilyClaimTypes
{
    /// <summary>The person's id at the sign-in plug-in (<see cref="UserAccount.ExternalId"/>).</summary>
    public const string ExternalId = "sub";

    /// <summary>The name to show.</summary>
    public const string Name = "name";

    /// <summary>The email address; optional.</summary>
    public const string Email = "email";

    /// <summary>The person's groups, one claim per group.</summary>
    public const string Groups = "groups";

    /// <summary>
    /// The key of the sign-in plug-in that started the session. The host sets it when the session
    /// starts; sign-in plug-ins leave it alone.
    /// </summary>
    public const string SignInPlugin = "fily_sign_in";

    /// <summary>
    /// The session's id (<see cref="UserSession.Id"/>). The host sets it when the session starts;
    /// sign-in plug-ins leave it alone.
    /// </summary>
    public const string SessionId = "fily_session_id";
}
