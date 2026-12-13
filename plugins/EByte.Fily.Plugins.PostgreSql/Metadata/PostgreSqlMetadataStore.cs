using EByte.Fily.Contracts.Metadata;
using EByte.Fily.Contracts.Uploads;
using EByte.Fily.Plugins.PostgreSql.Data;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace EByte.Fily.Plugins.PostgreSql.Metadata;

/// <summary>
/// The file tree and the unfinished uploads in PostgreSQL. Unique names are kept by unique
/// indexes, so two pods that add the same name at once cannot both succeed.
/// </summary>
internal sealed class PostgreSqlMetadataStore : IMetadataStore
{
    private readonly IDbContextFactory<FilyDbContext> _dbContextFactory;

    /// <summary>Creates the store.</summary>
    /// <param name="dbContextFactory">Creates a context per operation.</param>
    public PostgreSqlMetadataStore(IDbContextFactory<FilyDbContext> dbContextFactory)
    {
        _dbContextFactory = dbContextFactory;
    }

    /// <inheritdoc />
    public async Task<Node> GetOrCreateRootAsync(CancellationToken cancellationToken)
    {
        await using var filyDbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
        var root = await filyDbContext.Nodes.AsNoTracking().SingleOrDefaultAsync(n => n.ParentId == null, cancellationToken);
        if (root is not null)
        {
            return root;
        }

        var now = DateTimeOffset.UtcNow;
        filyDbContext.Nodes.Add(new Node(Guid.NewGuid(), null, NodeKind.Folder, string.Empty, 0, null, now, now));
        if (!await TrySaveAsync(filyDbContext, cancellationToken))
        {
            // Another pod created it at the same time.
            filyDbContext.ChangeTracker.Clear();
        }

        return await filyDbContext.Nodes.AsNoTracking().SingleAsync(n => n.ParentId == null, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<Node?> GetNodeAsync(Guid nodeId, CancellationToken cancellationToken)
    {
        await using var filyDbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
        return await filyDbContext.Nodes.AsNoTracking().SingleOrDefaultAsync(n => n.Id == nodeId, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<Node>> GetChildrenAsync(Guid parentId, CancellationToken cancellationToken)
    {
        await using var filyDbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
        return await filyDbContext.Nodes.AsNoTracking().Where(n => n.ParentId == parentId).ToListAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task<bool> TryAddNodeAsync(Node node, CancellationToken cancellationToken)
    {
        await using var filyDbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
        filyDbContext.Nodes.Add(node);
        return await TrySaveAsync(filyDbContext, cancellationToken);
    }

    /// <inheritdoc />
    public async Task AddUploadSessionAsync(UploadSession uploadSession, CancellationToken cancellationToken)
    {
        await using var filyDbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
        filyDbContext.UploadSessions.Add(uploadSession);
        await filyDbContext.SaveChangesAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task<UploadSession?> GetUploadSessionAsync(Guid uploadSessionId, CancellationToken cancellationToken)
    {
        await using var filyDbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
        return await filyDbContext.UploadSessions.AsNoTracking().SingleOrDefaultAsync(u => u.Id == uploadSessionId, cancellationToken);
    }

    /// <inheritdoc />
    public async Task RemoveUploadSessionAsync(Guid uploadSessionId, CancellationToken cancellationToken)
    {
        await using var filyDbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
        await filyDbContext.UploadSessions.Where(u => u.Id == uploadSessionId).ExecuteDeleteAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task<bool> TryCompleteUploadAsync(Guid uploadSessionId, Node fileNode, CancellationToken cancellationToken)
    {
        await using var filyDbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
        await using var dbContextTransaction = await filyDbContext.Database.BeginTransactionAsync(cancellationToken);
        await filyDbContext.UploadSessions.Where(u => u.Id == uploadSessionId).ExecuteDeleteAsync(cancellationToken);
        filyDbContext.Nodes.Add(fileNode);
        if (!await TrySaveAsync(filyDbContext, cancellationToken))
        {
            return false;
        }

        await dbContextTransaction.CommitAsync(cancellationToken);
        return true;
    }

    private static async Task<bool> TrySaveAsync(FilyDbContext filyDbContext, CancellationToken cancellationToken)
    {
        try
        {
            await filyDbContext.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            return false;
        }
    }
}
