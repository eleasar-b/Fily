using EByte.Fily.Contracts.Identity;
using EByte.Fily.Contracts.Metadata;
using EByte.Fily.Contracts.Uploads;
using EByte.Fily.Plugins.PostgreSql.DataProtection;
using EByte.Fily.Plugins.PostgreSql.Metadata;
using EByte.Fily.Plugins.PostgreSql.Plugins;
using Microsoft.EntityFrameworkCore;

namespace EByte.Fily.Plugins.PostgreSql.Data;

/// <summary>The PostgreSQL tables of the accounts, the file tree with its grants, the unfinished uploads, the orphaned blobs, the Data Protection keys and the plug-in states; plug-ins' own data is kept apart, one table per collection.</summary>
internal sealed class FilyDbContext : DbContext
{
    /// <summary>The column of <see cref="Users"/> that only <c>SetStorageWarningAsync</c> uses, so accounts do not show it.</summary>
    public const string StorageWarningProperty = "StorageWarning";

    /// <summary>Creates the context.</summary>
    /// <param name="dbContextOptions">The options, with the connection.</param>
    public FilyDbContext(DbContextOptions<FilyDbContext> dbContextOptions)
        : base(dbContextOptions)
    {
    }

    /// <summary>Gets the folders and files.</summary>
    public DbSet<Node> Nodes => Set<Node>();

    /// <summary>Gets the grants on folders and files.</summary>
    public DbSet<Grant> Grants => Set<Grant>();

    /// <summary>Gets the accounts of the people who have signed in.</summary>
    public DbSet<UserAccount> Users => Set<UserAccount>();

    /// <summary>Gets the sessions of the people who are signed in.</summary>
    public DbSet<UserSession> UserSessions => Set<UserSession>();

    /// <summary>Gets the unfinished uploads.</summary>
    public DbSet<UploadSession> UploadSessions => Set<UploadSession>();

    /// <summary>Gets the blobs no node uses any more, until the host's cleanup deletes them.</summary>
    public DbSet<OrphanedBlob> OrphanedBlobs => Set<OrphanedBlob>();

    /// <summary>Gets the thumbnails made for blobs.</summary>
    public DbSet<BlobThumbnail> Thumbnails => Set<BlobThumbnail>();

    /// <summary>Gets the Data Protection keys all pods share.</summary>
    public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();

    /// <summary>Gets which feature plug-ins administrators want loaded.</summary>
    public DbSet<PluginStateEntry> PluginStates => Set<PluginStateEntry>();

    /// <summary>Gets what each pod last reported about its plug-ins.</summary>
    public DbSet<PluginReportEntry> PluginReports => Set<PluginReportEntry>();

    /// <inheritdoc />
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Node>(entityTypeBuilder =>
        {
            entityTypeBuilder.ToTable("fily_nodes");
            entityTypeBuilder.Property(n => n.Kind).HasConversion<short>();
            // Removing a node removes everything below it.
            entityTypeBuilder.HasOne<Node>().WithMany().HasForeignKey(n => n.ParentId).OnDelete(DeleteBehavior.Cascade);

            // One home folder per account; it is the only node of the account without a parent.
            entityTypeBuilder.HasIndex([nameof(Node.OwnerId)], "ix_fily_nodes_home").IsUnique().HasFilter("parent_id is null");
            entityTypeBuilder.HasIndex([nameof(Node.OwnerId)], "ix_fily_nodes_owner");
            entityTypeBuilder.HasIndex(n => n.BlobId);
            entityTypeBuilder.HasIndex(n => n.Trashed).HasFilter("trashed is not null");
        });
        modelBuilder.Entity<Grant>(entityTypeBuilder =>
        {
            entityTypeBuilder.ToTable("fily_grants");
            entityTypeBuilder.HasKey(g => new { g.NodeId, g.PrincipalKind, g.PrincipalId });
            entityTypeBuilder.Property(g => g.PrincipalKind).HasConversion<short>();
            entityTypeBuilder.Property(g => g.AccessLevel).HasConversion<short>();
            entityTypeBuilder.HasOne<Node>().WithMany().HasForeignKey(g => g.NodeId).OnDelete(DeleteBehavior.Cascade);
            entityTypeBuilder.HasIndex(g => new { g.PrincipalKind, g.PrincipalId });
        });
        modelBuilder.Entity<UserAccount>(entityTypeBuilder =>
        {
            entityTypeBuilder.ToTable("fily_users");
            entityTypeBuilder.Property<StorageWarningLevel>(StorageWarningProperty).HasConversion<short>();
            entityTypeBuilder.ComplexProperty(u => u.Quota).Property(q => q.Kind).HasConversion<short>();
            entityTypeBuilder.HasIndex(u => new { u.SignInPluginKey, u.ExternalId }).IsUnique();
        });
        modelBuilder.Entity<UserSession>(entityTypeBuilder =>
        {
            entityTypeBuilder.ToTable("fily_user_sessions");
            entityTypeBuilder.HasOne<UserAccount>().WithMany().HasForeignKey(s => s.UserId).OnDelete(DeleteBehavior.Cascade);
            entityTypeBuilder.HasIndex(s => s.UserId);
            entityTypeBuilder.HasIndex(s => s.LastActive);
        });
        modelBuilder.Entity<UploadSession>(entityTypeBuilder =>
        {
            entityTypeBuilder.ToTable("fily_upload_sessions");
            entityTypeBuilder.HasIndex(u => u.OwnerId);
        });
        modelBuilder.Entity<OrphanedBlob>(entityTypeBuilder =>
        {
            entityTypeBuilder.ToTable("fily_orphaned_blobs");
            entityTypeBuilder.HasKey(o => o.BlobId);
            entityTypeBuilder.HasIndex(o => o.Orphaned);
        });
        modelBuilder.Entity<BlobThumbnail>(entityTypeBuilder =>
        {
            entityTypeBuilder.ToTable("fily_thumbnails");
            entityTypeBuilder.HasKey(t => t.BlobId);
        });
        modelBuilder.Entity<DataProtectionKey>(entityTypeBuilder =>
        {
            entityTypeBuilder.ToTable("fily_data_protection_keys");
        });
        modelBuilder.Entity<PluginStateEntry>(entityTypeBuilder =>
        {
            entityTypeBuilder.ToTable("fily_plugin_states");
            entityTypeBuilder.HasKey(p => p.PluginId);
        });
        modelBuilder.Entity<PluginReportEntry>(entityTypeBuilder =>
        {
            entityTypeBuilder.ToTable("fily_plugin_reports");
            entityTypeBuilder.HasKey(r => r.Instance);
        });

        foreach (var property in modelBuilder.Model.GetEntityTypes().SelectMany(e => e.GetProperties()))
        {
            property.SetColumnName(SnakeCase(property.Name));
        }

        foreach (var complexProperty in modelBuilder.Model.GetEntityTypes().SelectMany(e => e.GetComplexProperties()))
        {
            foreach (var property in complexProperty.ComplexType.GetProperties())
            {
                property.SetColumnName(SnakeCase(complexProperty.Name + property.Name));
            }
        }
    }

    private static string SnakeCase(string name)
    {
        return string.Concat(name.Select((c, i) => i > 0 && char.IsUpper(c) ? "_" + char.ToLowerInvariant(c) : char.ToLowerInvariant(c).ToString()));
    }
}
