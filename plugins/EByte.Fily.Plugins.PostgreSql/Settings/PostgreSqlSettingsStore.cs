using EByte.Fily.Contracts.Settings;
using EByte.Fily.Plugins.PostgreSql.Data;
using Microsoft.EntityFrameworkCore;

namespace EByte.Fily.Plugins.PostgreSql.Settings;

/// <summary>Keeps the values saved on the settings page in PostgreSQL.</summary>
internal sealed class PostgreSqlSettingsStore : ISettingsStore
{
    private readonly IDbContextFactory<FilyDbContext> _dbContextFactory;

    /// <summary>Creates the store.</summary>
    /// <param name="dbContextFactory">Creates the database context.</param>
    public PostgreSqlSettingsStore(IDbContextFactory<FilyDbContext> dbContextFactory)
    {
        _dbContextFactory = dbContextFactory;
    }

    /// <inheritdoc />
    public async Task<StoredSettings> LoadAsync(CancellationToken cancellationToken)
    {
        await using var filyDbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
        // One transaction, so the version matches the values.
        await using var dbContextTransaction = await filyDbContext.Database.BeginTransactionAsync(System.Data.IsolationLevel.RepeatableRead, cancellationToken);
        var version = await filyDbContext.SettingsVersions.Where(v => v.Id == SettingsVersion.RowId).Select(v => v.Version).SingleAsync(cancellationToken);
        var settings = await filyDbContext.Settings.AsNoTracking()
            .Select(s => new StoredSetting(s.Key, s.Value, s.IsSecret))
            .ToListAsync(cancellationToken);
        return new StoredSettings(version, settings);
    }

    /// <inheritdoc />
    public async Task<long> SaveAsync(IReadOnlyList<StoredSetting> saved, IReadOnlyList<string> removed, string changedBy, CancellationToken cancellationToken)
    {
        await using var filyDbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
        await using var dbContextTransaction = await filyDbContext.Database.BeginTransactionAsync(cancellationToken);
        // Raising the version first locks its row, so saves from several pods run one after another.
        var versions = await filyDbContext.Database
            .SqlQuery<long>($"update fily_settings_version set version = version + 1 where id = {SettingsVersion.RowId} returning version as \"Value\"")
            .ToListAsync(cancellationToken);
        var version = versions.Single();
        var keys = saved.Select(s => s.Key).Concat(removed).ToList();
        var settingEntries = await filyDbContext.Settings.Where(s => keys.Contains(s.Key)).ToDictionaryAsync(s => s.Key, cancellationToken);
        var now = DateTimeOffset.UtcNow;
        foreach (var storedSetting in saved)
        {
            if (!settingEntries.TryGetValue(storedSetting.Key, out var settingEntry))
            {
                settingEntry = new SettingEntry { Key = storedSetting.Key, Value = storedSetting.Value, UpdatedBy = changedBy };
                filyDbContext.Settings.Add(settingEntry);
            }

            settingEntry.Value = storedSetting.Value;
            settingEntry.IsSecret = storedSetting.IsSecret;
            settingEntry.UpdatedBy = changedBy;
            settingEntry.UpdatedAt = now;
        }

        filyDbContext.Settings.RemoveRange(removed.Where(settingEntries.ContainsKey).Select(k => settingEntries[k]));
        await filyDbContext.SaveChangesAsync(cancellationToken);
        await dbContextTransaction.CommitAsync(cancellationToken);
        return version;
    }
}
