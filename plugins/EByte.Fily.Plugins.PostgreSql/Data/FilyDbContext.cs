using EByte.Fily.Contracts.Metadata;
using EByte.Fily.Contracts.Uploads;
using EByte.Fily.Plugins.PostgreSql.DataProtection;
using Microsoft.EntityFrameworkCore;

namespace EByte.Fily.Plugins.PostgreSql.Data;

/// <summary>The PostgreSQL tables of the file tree, the unfinished uploads and the Data Protection keys.</summary>
internal sealed class FilyDbContext : DbContext
{
    /// <summary>Creates the context.</summary>
    /// <param name="dbContextOptions">The options, with the connection.</param>
    public FilyDbContext(DbContextOptions<FilyDbContext> dbContextOptions)
        : base(dbContextOptions)
    {
    }

    /// <summary>Gets the folders and files.</summary>
    public DbSet<Node> Nodes => Set<Node>();

    /// <summary>Gets the unfinished uploads.</summary>
    public DbSet<UploadSession> UploadSessions => Set<UploadSession>();

    /// <summary>Gets the Data Protection keys all pods share.</summary>
    public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();

    /// <inheritdoc />
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Node>(entityTypeBuilder =>
        {
            entityTypeBuilder.ToTable("fily_nodes");
            entityTypeBuilder.Property(n => n.Kind).HasConversion<short>();
            entityTypeBuilder.HasOne<Node>().WithMany().HasForeignKey(n => n.ParentId).OnDelete(DeleteBehavior.Restrict);

            // At most one root: NULL counts as a value here.
            entityTypeBuilder.HasIndex(n => n.ParentId).IsUnique().AreNullsDistinct(false).HasFilter("parent_id is null").HasDatabaseName("ix_fily_nodes_single_root");
        });
        modelBuilder.Entity<UploadSession>(entityTypeBuilder =>
        {
            entityTypeBuilder.ToTable("fily_upload_sessions");
        });
        modelBuilder.Entity<DataProtectionKey>(entityTypeBuilder =>
        {
            entityTypeBuilder.ToTable("fily_data_protection_keys");
        });

        foreach (var property in modelBuilder.Model.GetEntityTypes().SelectMany(e => e.GetProperties()))
        {
            property.SetColumnName(SnakeCase(property.Name));
        }
    }

    private static string SnakeCase(string name)
    {
        return string.Concat(name.Select((c, i) => i > 0 && char.IsUpper(c) ? "_" + char.ToLowerInvariant(c) : char.ToLowerInvariant(c).ToString()));
    }
}
