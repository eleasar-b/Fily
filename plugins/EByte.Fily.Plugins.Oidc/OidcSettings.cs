namespace EByte.Fily.Plugins.Oidc;

/// <summary>The configuration keys of the plug-in, below <c>Fily:Oidc</c>.</summary>
internal static class OidcSettings
{
    /// <summary>The identity provider's issuer URL, such as <c>https://keycloak.example.com/realms/fily</c>.</summary>
    public const string Authority = "Fily:Oidc:Authority";

    /// <summary>Fily's client id at the identity provider.</summary>
    public const string ClientId = "Fily:Oidc:ClientId";

    /// <summary>Fily's client secret at the identity provider.</summary>
    public const string ClientSecret = "Fily:Oidc:ClientSecret";

    /// <summary>Whether the authority must use HTTPS (default <see langword="true"/>); only for development.</summary>
    public const string RequireHttpsMetadata = "Fily:Oidc:RequireHttpsMetadata";
}
