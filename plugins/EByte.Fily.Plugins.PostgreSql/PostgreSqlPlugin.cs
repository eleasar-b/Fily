using EByte.Fily.Contracts;
using EByte.Fily.Contracts.Coordination;
using EByte.Fily.Contracts.Data.Provider;
using EByte.Fily.Contracts.Identity;
using EByte.Fily.Contracts.Messaging;
using EByte.Fily.Contracts.Metadata;
using EByte.Fily.Contracts.Plugins;
using EByte.Fily.Contracts.Settings;
using EByte.Fily.Plugins.PostgreSql;
using EByte.Fily.Plugins.PostgreSql.Data;
using EByte.Fily.Plugins.PostgreSql.DataProtection;
using EByte.Fily.Plugins.PostgreSql.Leases;
using EByte.Fily.Plugins.PostgreSql.Messaging;
using EByte.Fily.Plugins.PostgreSql.Metadata;
using EByte.Fily.Plugins.PostgreSql.PluginData;
using EByte.Fily.Plugins.PostgreSql.Plugins;
using EByte.Fily.Plugins.PostgreSql.Settings;
using EByte.Fily.Plugins.PostgreSql.Users;
using EByte.Splicer;
using Microsoft.AspNetCore.DataProtection.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Npgsql;

[assembly: SplicerPlugin("b8e2a6d4-3c1f-4e7a-9b5d-0f6c8a2e4d17", "Fily.PostgreSql", DisplayName = "PostgreSQL")]
[assembly: FilyPlugin(Stage = PluginStage.Infrastructure)]

namespace EByte.Fily.Plugins.PostgreSql;

/// <summary>
/// Keeps the accounts, the file tree and its grants, the unfinished uploads and the Data Protection keys in PostgreSQL, and hands
/// out leases as advisory locks and events through LISTEN and NOTIFY. Also keeps the values saved on the settings page, the states of the plug-ins page and every plug-in's own data.
/// </summary>
public sealed class PostgreSqlPlugin : IPlugin
{
    private const long MigrationLockKey = 0x46696C794D696772; // "FilyMigr"

    /// <inheritdoc />
    public void ConfigureServices(IServiceCollection services)
    {
        // The plug-in owns the data source, so unloading disposes it with its pool and pruning timer.
        // A connection string passed to UseNpgsql would create one that nothing disposes.
        services.AddSingleton(serviceProvider =>
        {
            return NpgsqlDataSource.Create(ReadConnectionString(serviceProvider.GetRequiredService<IConfiguration>()));
        });
        services.AddDbContextFactory<FilyDbContext>((serviceProvider, dbContextOptionsBuilder) =>
        {
            dbContextOptionsBuilder.UseNpgsql(serviceProvider.GetRequiredService<NpgsqlDataSource>());
        });
        services.AddSingleton<IMetadataStore, PostgreSqlMetadataStore>();
        services.AddSingleton<IUserStore, PostgreSqlUserStore>();
        services.AddSingleton<IXmlRepository, PostgreSqlXmlRepository>();
        services.AddSingleton<ISettingsStore, PostgreSqlSettingsStore>();
        services.AddSingleton<IPluginStateStore, PostgreSqlPluginStateStore>();
        services.AddSingleton<IPluginDataProvider, PostgreSqlPluginDataProvider>();
        services.AddSingleton<ILeaseProvider>(serviceProvider =>
        {
            return new PostgreSqlLeaseProvider(ReadConnectionString(serviceProvider.GetRequiredService<IConfiguration>()));
        });
        services.AddSingleton<IEventBus>(serviceProvider =>
        {
            return new PostgreSqlEventBus(
                serviceProvider.GetRequiredService<NpgsqlDataSource>(),
                ReadConnectionString(serviceProvider.GetRequiredService<IConfiguration>()),
                serviceProvider.GetRequiredService<ILogger<PostgreSqlEventBus>>());
        });
    }

    /// <inheritdoc />
    public void OnStarted(IServiceProvider serviceProvider)
    {
        // EF Core's own migration lock does not stop two pods that start together on an empty database
        // from both creating the first tables, so one session-level advisory lock guards the whole run.
        using var filyDbContext = serviceProvider.GetRequiredService<IDbContextFactory<FilyDbContext>>().CreateDbContext();
        filyDbContext.Database.OpenConnection();
        filyDbContext.Database.ExecuteSql($"select pg_advisory_lock({MigrationLockKey})");
        try
        {
            filyDbContext.Database.Migrate();
        }
        finally
        {
            filyDbContext.Database.ExecuteSql($"select pg_advisory_unlock({MigrationLockKey})");
        }
    }

    private static string ReadConnectionString(IConfiguration configuration)
    {
        var connectionString = configuration.GetSection(PostgreSqlOptions.Section).Get<PostgreSqlOptions>()?.ConnectionString;
        return string.IsNullOrWhiteSpace(connectionString)
            ? throw new InvalidOperationException($"Set {PostgreSqlOptions.Section}:ConnectionString to the PostgreSQL connection string.")
            : connectionString;
    }
}
