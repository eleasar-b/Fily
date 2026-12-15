using EByte.Fily.Contracts.Settings;

namespace EByte.Fily.Plugins.PostgreSql;

/// <summary>The plug-in's settings, below <c>Fily:PostgreSql</c>; only the deployment sets them.</summary>
[Settings(Section, Title = "PostgreSQL")]
public sealed class PostgreSqlOptions
{
    /// <summary>The configuration section of the plug-in.</summary>
    public const string Section = "Fily:PostgreSql";

    /// <summary>Gets or sets the connection string of the database.</summary>
    [Setting("Connection string", Description = "Host, database and credentials of the PostgreSQL database.")]
    [Secret]
    [Bootstrap]
    public string ConnectionString { get; set; } = "";
}
