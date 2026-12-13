using EByte.Fily.Contracts.Coordination;
using EByte.Fily.Contracts.Metadata;
using EByte.Fily.Plugins.PostgreSql;
using EByte.Fily.Plugins.PostgreSql.Leases;
using EByte.Fily.Plugins.PostgreSql.Metadata;
using EByte.Splicer;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

[assembly: SplicerPlugin("b8e2a6d4-3c1f-4e7a-9b5d-0f6c8a2e4d17", "Fily.PostgreSql", DisplayName = "PostgreSQL metadata store and leases")]

namespace EByte.Fily.Plugins.PostgreSql;

/// <summary>Keeps the file tree and the unfinished uploads in PostgreSQL, and hands out leases as advisory locks.</summary>
public sealed class PostgreSqlPlugin : IPlugin
{
    /// <summary>The configuration key of the connection string.</summary>
    public const string ConnectionStringKey = "Fily:PostgreSql:ConnectionString";

    /// <inheritdoc />
    public void ConfigureServices(IServiceCollection services)
    {
        services.AddSingleton(serviceProvider =>
        {
            return NpgsqlDataSource.Create(ReadConnectionString(serviceProvider.GetRequiredService<IConfiguration>()));
        });
        services.AddSingleton<IMetadataStore, PostgreSqlMetadataStore>();
        services.AddSingleton<ILeaseProvider>(serviceProvider =>
        {
            return new PostgreSqlLeaseProvider(ReadConnectionString(serviceProvider.GetRequiredService<IConfiguration>()));
        });
    }

    /// <inheritdoc />
    public void OnStarted(IServiceProvider serviceProvider)
    {
        PostgreSqlSchema.Create(serviceProvider.GetRequiredService<NpgsqlDataSource>());
    }

    private static string ReadConnectionString(IConfiguration configuration)
    {
        var connectionString = configuration[ConnectionStringKey];
        return string.IsNullOrWhiteSpace(connectionString)
            ? throw new InvalidOperationException($"Set {ConnectionStringKey} to the PostgreSQL connection string.")
            : connectionString;
    }
}
