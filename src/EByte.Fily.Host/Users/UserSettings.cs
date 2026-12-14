namespace EByte.Fily.Host.Users;

/// <summary>The configuration keys of accounts and quotas.</summary>
internal static class UserSettings
{
    /// <summary>The group at the identity provider whose members administer Fily; default <see cref="DefaultAdminGroup"/>.</summary>
    public const string AdminGroup = "Fily:Users:AdminGroup";

    /// <summary>The storage each account may use unless an administrator set its own quota; empty for no limit.</summary>
    public const string DefaultQuotaBytes = "Fily:Users:DefaultQuotaBytes";

    /// <summary>The admin group if none is configured.</summary>
    public const string DefaultAdminGroup = "fily-admins";

    /// <summary>The claim with the person's groups (Keycloak, Authentik and Entra ID all use it).</summary>
    public const string GroupsClaim = "groups";
}
