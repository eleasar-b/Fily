namespace EByte.Fily.Contracts.Plugins;

/// <summary>What one pod last reported about its plug-ins.</summary>
/// <param name="Instance">The pod's name.</param>
/// <param name="ReportedAt">When the pod reported.</param>
/// <param name="States">The state of every plug-in on that pod.</param>
public sealed record PluginInstanceReport(string Instance, DateTimeOffset ReportedAt, IReadOnlyList<PluginInstanceState> States);
