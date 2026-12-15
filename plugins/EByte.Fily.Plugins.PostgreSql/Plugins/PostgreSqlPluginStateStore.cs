using System.Text.Json;
using EByte.Fily.Contracts.Plugins;
using EByte.Fily.Plugins.PostgreSql.Data;
using Microsoft.EntityFrameworkCore;

namespace EByte.Fily.Plugins.PostgreSql.Plugins;

/// <summary>Keeps the plug-ins page's states in PostgreSQL.</summary>
internal sealed class PostgreSqlPluginStateStore : IPluginStateStore
{
    private readonly IDbContextFactory<FilyDbContext> _dbContextFactory;

    /// <summary>Creates the store.</summary>
    /// <param name="dbContextFactory">Creates the database context.</param>
    public PostgreSqlPluginStateStore(IDbContextFactory<FilyDbContext> dbContextFactory)
    {
        _dbContextFactory = dbContextFactory;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<PluginDesiredState>> GetDesiredStatesAsync(CancellationToken cancellationToken)
    {
        await using var filyDbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
        var pluginStateEntries = await filyDbContext.PluginStates.AsNoTracking().ToListAsync(cancellationToken);
        return pluginStateEntries.Select(ToDesiredState).ToList();
    }

    /// <inheritdoc />
    public async Task<PluginDesiredState> SetDesiredStateAsync(Guid pluginId, bool loaded, bool reload, string changedBy, CancellationToken cancellationToken)
    {
        await using var filyDbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
        var changedAt = DateTimeOffset.UtcNow;
        // One statement, so changes from several pods count up one after another.
        var pluginStateEntries = await filyDbContext.PluginStates
            .FromSql($"""
                insert into fily_plugin_states (plugin_id, loaded, generation, reload_generation, changed_by, changed_at)
                values ({pluginId}, {loaded}, 1, case when {reload} then 1 else 0 end, {changedBy}, {changedAt})
                on conflict (plugin_id) do update set
                    loaded = excluded.loaded,
                    generation = fily_plugin_states.generation + 1,
                    reload_generation = case when {reload} then fily_plugin_states.generation + 1 else fily_plugin_states.reload_generation end,
                    changed_by = excluded.changed_by,
                    changed_at = excluded.changed_at
                returning *
                """)
            .AsNoTracking()
            .ToListAsync(cancellationToken);
        return ToDesiredState(pluginStateEntries.Single());
    }

    /// <inheritdoc />
    public async Task ReportAsync(string instance, IReadOnlyList<PluginInstanceState> states, CancellationToken cancellationToken)
    {
        await using var filyDbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
        var json = JsonSerializer.Serialize(states);
        var reportedAt = DateTimeOffset.UtcNow;
        await filyDbContext.Database.ExecuteSqlAsync(
            $"""
            insert into fily_plugin_reports (instance, reported_at, states) values ({instance}, {reportedAt}, {json})
            on conflict (instance) do update set reported_at = excluded.reported_at, states = excluded.states
            """,
            cancellationToken);
        // Instances that were killed never removed their report; pod names do not come back.
        await filyDbContext.PluginReports.Where(r => r.ReportedAt < reportedAt.AddDays(-1)).ExecuteDeleteAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<PluginInstanceReport>> GetReportsAsync(DateTimeOffset since, CancellationToken cancellationToken)
    {
        await using var filyDbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
        var pluginReportEntries = await filyDbContext.PluginReports.AsNoTracking()
            .Where(r => r.ReportedAt >= since)
            .OrderBy(r => r.Instance)
            .ToListAsync(cancellationToken);
        return pluginReportEntries
            .Select(r => new PluginInstanceReport(r.Instance, r.ReportedAt, JsonSerializer.Deserialize<List<PluginInstanceState>>(r.States) ?? []))
            .ToList();
    }

    /// <inheritdoc />
    public async Task RemoveReportAsync(string instance, CancellationToken cancellationToken)
    {
        await using var filyDbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
        await filyDbContext.PluginReports.Where(r => r.Instance == instance).ExecuteDeleteAsync(cancellationToken);
    }

    private static PluginDesiredState ToDesiredState(PluginStateEntry pluginStateEntry)
    {
        return new PluginDesiredState(
            pluginStateEntry.PluginId,
            pluginStateEntry.Loaded,
            pluginStateEntry.Generation,
            pluginStateEntry.ReloadGeneration,
            pluginStateEntry.ChangedBy,
            pluginStateEntry.ChangedAt);
    }
}
