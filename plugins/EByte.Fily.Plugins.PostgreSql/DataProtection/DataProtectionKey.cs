namespace EByte.Fily.Plugins.PostgreSql.DataProtection;

/// <summary>An ASP.NET Data Protection key, as the XML the key manager writes.</summary>
internal sealed class DataProtectionKey
{
    /// <summary>Gets or sets the row's id.</summary>
    public long Id { get; set; }

    /// <summary>Gets or sets the key manager's name for the key.</summary>
    public string? FriendlyName { get; set; }

    /// <summary>Gets or sets the key's XML.</summary>
    public required string Xml { get; set; }
}
