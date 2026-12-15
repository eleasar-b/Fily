namespace EByte.Fily.Plugins.PostgreSql.Plugins;

/// <summary>What one pod last reported about its plug-ins.</summary>
internal sealed class PluginReportEntry
{
    /// <summary>Gets or sets the pod's name.</summary>
    public required string Instance { get; set; }

    /// <summary>Gets or sets when the pod reported.</summary>
    public DateTimeOffset ReportedAt { get; set; }

    /// <summary>Gets or sets the states of the pod's plug-ins as JSON.</summary>
    public required string States { get; set; }
}
