using EByte.Fily.Contracts.Roles;

namespace EByte.Fily.Contracts.Plugins;

/// <summary>
/// Keeps, for all pods, which feature plug-ins an administrator wants loaded and what each pod
/// reports about them. The database plug-in implements it; only the host uses it, for the plug-ins page.
/// </summary>
[FilyRole("Fily.MetadataStore", "Metadata store", RoleCardinality.ExactlyOne)]
[HostOnly]
public interface IPluginStateStore
{
    /// <summary>Loads what administrators have set; plug-ins without an entry have never been changed and are loaded.</summary>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>One entry per plug-in that has been changed.</returns>
    Task<IReadOnlyList<PluginDesiredState>> GetDesiredStatesAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Sets whether a plug-in should be loaded and raises its generation by one, so that every pod
    /// acts on it again, even when the value stays the same (such as loading a plug-in that failed).
    /// </summary>
    /// <param name="pluginId">The plug-in's id, which stays the same across versions.</param>
    /// <param name="loaded">Whether the plug-in should be loaded.</param>
    /// <param name="reload">Whether pods that have it loaded should reload it.</param>
    /// <param name="changedBy">Who made the change, such as the account's name.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The plug-in's entry after the change.</returns>
    Task<PluginDesiredState> SetDesiredStateAsync(Guid pluginId, bool loaded, bool reload, string changedBy, CancellationToken cancellationToken);

    /// <summary>Replaces what one pod reports about its plug-ins and records when it did.</summary>
    /// <param name="instance">The pod's name, unique among the running pods.</param>
    /// <param name="states">The state of every plug-in on that pod.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>A task that completes when the report is saved.</returns>
    Task ReportAsync(string instance, IReadOnlyList<PluginInstanceState> states, CancellationToken cancellationToken);

    /// <summary>Loads the reports of the pods that reported at or after <paramref name="since"/>.</summary>
    /// <param name="since">Reports older than this are left out, because their pods have most likely stopped.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>One report per pod.</returns>
    Task<IReadOnlyList<PluginInstanceReport>> GetReportsAsync(DateTimeOffset since, CancellationToken cancellationToken);

    /// <summary>Removes a pod's report, such as when it shuts down.</summary>
    /// <param name="instance">The pod's name.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>A task that completes when the report is gone.</returns>
    Task RemoveReportAsync(string instance, CancellationToken cancellationToken);
}
