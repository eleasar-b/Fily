using EByte.Fily.Contracts.Plugins;

namespace EByte.Fily.Host.Tests.Fakes;

/// <summary>Keeps the plug-ins page's states in memory, in place of the PostgreSQL plug-in.</summary>
internal sealed class InMemoryPluginStateStore : IPluginStateStore
{
    private readonly Lock _lock = new();
    private readonly Dictionary<Guid, PluginDesiredState> _desiredStates = [];
    private readonly Dictionary<string, PluginInstanceReport> _reports = [];

    /// <inheritdoc />
    public Task<IReadOnlyList<PluginDesiredState>> GetDesiredStatesAsync(CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            return Task.FromResult<IReadOnlyList<PluginDesiredState>>([.. _desiredStates.Values]);
        }
    }

    /// <inheritdoc />
    public Task<PluginDesiredState> SetDesiredStateAsync(Guid pluginId, bool loaded, bool reload, string changedBy, CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            var old = _desiredStates.GetValueOrDefault(pluginId);
            var generation = (old?.Generation ?? 0) + 1;
            var desiredState = new PluginDesiredState(pluginId, loaded, generation, reload ? generation : old?.ReloadGeneration ?? 0, changedBy, DateTimeOffset.UtcNow);
            _desiredStates[pluginId] = desiredState;
            return Task.FromResult(desiredState);
        }
    }

    /// <inheritdoc />
    public Task ReportAsync(string instance, IReadOnlyList<PluginInstanceState> states, CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            _reports[instance] = new PluginInstanceReport(instance, DateTimeOffset.UtcNow, states);
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<PluginInstanceReport>> GetReportsAsync(DateTimeOffset since, CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            return Task.FromResult<IReadOnlyList<PluginInstanceReport>>([.. _reports.Values.Where(r => r.ReportedAt >= since).OrderBy(r => r.Instance, StringComparer.Ordinal)]);
        }
    }

    /// <inheritdoc />
    public Task RemoveReportAsync(string instance, CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            _reports.Remove(instance);
        }

        return Task.CompletedTask;
    }
}
