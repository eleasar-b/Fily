using EByte.Fily.Contracts.Settings;

namespace EByte.Fily.Plugins.Oidc;

/// <summary>
/// The plug-in's settings, below <c>Fily:Oidc</c>. Only the deployment sets those that sign-in needs:
/// a wrong value on the settings page would keep everybody, administrators too, from signing in to fix it.
/// </summary>
[Settings(Section, Title = "OpenID Connect sign-in")]
public sealed class OidcOptions
{
    /// <summary>The configuration section of the plug-in.</summary>
    public const string Section = "Fily:Oidc";

    /// <summary>Gets or sets the identity provider's address.</summary>
    [Setting("Authority", Description = "Address of the identity provider, such as https://login.example.com/realms/main.")]
    [Bootstrap]
    public string Authority { get; set; } = "";

    /// <summary>Gets or sets the client ID Fily signs in with.</summary>
    [Setting("Client ID")]
    [Bootstrap]
    public string ClientId { get; set; } = "";

    /// <summary>Gets or sets the client secret.</summary>
    [Setting("Client secret")]
    [Secret]
    [Bootstrap]
    public string ClientSecret { get; set; } = "";

    /// <summary>Gets or sets a value indicating whether the identity provider's metadata must come over HTTPS.</summary>
    [Setting("Require HTTPS", Description = "Turn off only for a development identity provider on plain HTTP.")]
    [Bootstrap]
    public bool RequireHttpsMetadata { get; set; } = true;

    /// <summary>Gets or sets a value indicating whether an identity provider with a revoked certificate is refused.</summary>
    [Setting("Check for revoked certificates", Description = "Refuses the identity provider if its certificate is revoked, or if the certificate authority cannot be asked. Turn off only if your certificate authority publishes no revocation list.")]
    [Bootstrap]
    public bool CheckCertificateRevocation { get; set; } = true;

    /// <summary>Gets or sets the identity provider's page where people change their profile; empty for none.</summary>
    [Setting("Account page URL", Description = "Page where people change their name, email or password, such as https://login.example.com/realms/main/account. My account links to it. Empty for no link.")]
    public string? AccountPageUrl { get; set; }
}
