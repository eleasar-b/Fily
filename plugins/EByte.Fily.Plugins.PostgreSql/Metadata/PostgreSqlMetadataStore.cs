using EByte.Fily.Contracts.Metadata;
using EByte.Fily.Contracts.Sharing;
using EByte.Fily.Contracts.Uploads;
using EByte.Fily.Plugins.PostgreSql.Data;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace EByte.Fily.Plugins.PostgreSql.Metadata;

/// <summary>
/// The file tree, its grants and share links, and the unfinished uploads in PostgreSQL. Unique names are kept by unique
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
    public async Task<Node> GetOrCreateHomeAsync(Guid ownerId, CancellationToken cancellationToken)
    {
        await using var filyDbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
        var home = await FindHomeAsync(filyDbContext, ownerId, cancellationToken);
        if (home is not null)
        {
            return home;
        }

        var now = DateTimeOffset.UtcNow;
        filyDbContext.Nodes.Add(new Node(Guid.NewGuid(), null, ownerId, NodeKind.Folder, string.Empty, 0, null, now, now));
        if (!await TrySaveAsync(filyDbContext, cancellationToken))
        {
            // Another pod created it at the same time.
            filyDbContext.ChangeTracker.Clear();
        }

        return (await FindHomeAsync(filyDbContext, ownerId, cancellationToken))!;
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
    public async Task<IReadOnlyList<Node>> GetPathAsync(Guid nodeId, CancellationToken cancellationToken)
    {
        await using var filyDbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
        var path = await filyDbContext.Nodes.FromSql($"""
            with recursive path as (
                select n.*, 0 as depth from fily_nodes n where n.id = {nodeId}
                union all
                select p.*, path.depth + 1 from fily_nodes p join path on p.id = path.parent_id)
            select id, parent_id, owner_id, kind, name, size, blob_id, created, modified from path order by depth desc
            """).AsNoTracking().ToListAsync(cancellationToken);
        return path;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<Node>> GetNodesWithAncestorsAsync(IReadOnlyCollection<Guid> nodeIds, CancellationToken cancellationToken)
    {
        await using var filyDbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
        var ids = nodeIds.ToArray();
        return await filyDbContext.Nodes.FromSql($"""
            with recursive path as (
                select n.* from fily_nodes n where n.id = any({ids})
                union
                select p.* from fily_nodes p join path on p.id = path.parent_id)
            select id, parent_id, owner_id, kind, name, size, blob_id, created, modified from path
            """).AsNoTracking().ToListAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task<bool> TryAddNodeAsync(Node node, CancellationToken cancellationToken)
    {
        await using var filyDbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
        filyDbContext.Nodes.Add(node);
        return await TrySaveAsync(filyDbContext, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<bool> TryAddUploadSessionAsync(UploadSession uploadSession, long? quotaBytes, CancellationToken cancellationToken)
    {
        await using var filyDbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
        await using var dbContextTransaction = await filyDbContext.Database.BeginTransactionAsync(cancellationToken);
        if (quotaBytes is not null)
        {
            // One check at a time per owner, on every pod; the lock ends with the transaction.
            var ownerId = uploadSession.OwnerId;
            await filyDbContext.Database.ExecuteSqlAsync($"select pg_advisory_xact_lock({QuotaLockKey(ownerId)})", cancellationToken);
            // Expired sessions may still be here until the host's hourly cleanup removes them.
            var since = uploadSession.Created - UploadSession.Lifetime;
            var usedBytes = await filyDbContext.Nodes.Where(n => n.OwnerId == ownerId).SumAsync(n => n.Size, cancellationToken)
                + await filyDbContext.UploadSessions.Where(u => u.OwnerId == ownerId && u.LastActivity > since).SumAsync(u => u.Length, cancellationToken);
            if (usedBytes + uploadSession.Length > quotaBytes)
            {
                return false;
            }
        }

        filyDbContext.UploadSessions.Add(uploadSession);
        await filyDbContext.SaveChangesAsync(cancellationToken);
        await dbContextTransaction.CommitAsync(cancellationToken);
        return true;
    }

    /// <inheritdoc />
    public async Task<UploadSession?> GetUploadSessionAsync(Guid uploadSessionId, CancellationToken cancellationToken)
    {
        await using var filyDbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
        return await filyDbContext.UploadSessions.AsNoTracking().SingleOrDefaultAsync(u => u.Id == uploadSessionId, cancellationToken);
    }

    /// <inheritdoc />
    public async Task TouchUploadSessionAsync(Guid uploadSessionId, DateTimeOffset lastActivity, CancellationToken cancellationToken)
    {
        await using var filyDbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
        await filyDbContext.UploadSessions
            .Where(u => u.Id == uploadSessionId)
            .ExecuteUpdateAsync(s => s.SetProperty(u => u.LastActivity, lastActivity), cancellationToken);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<UploadSession>> GetIdleUploadSessionsAsync(DateTimeOffset idleSince, int limit, CancellationToken cancellationToken)
    {
        await using var filyDbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
        return await filyDbContext.UploadSessions.AsNoTracking()
            .Where(u => u.LastActivity <= idleSince)
            .OrderBy(u => u.LastActivity)
            .Take(limit)
            .ToListAsync(cancellationToken);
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

    /// <inheritdoc />
    public async Task<IReadOnlyDictionary<Guid, long>> GetUsedBytesAsync(CancellationToken cancellationToken)
    {
        await using var filyDbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
        return await filyDbContext.Nodes
            .GroupBy(n => n.OwnerId)
            .Select(g => new { OwnerId = g.Key, Size = g.Sum(n => n.Size) })
            .ToDictionaryAsync(g => g.OwnerId, g => g.Size, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<Grant>> GetGrantsAsync(IReadOnlyCollection<Guid> nodeIds, CancellationToken cancellationToken)
    {
        await using var filyDbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
        return await filyDbContext.Grants.AsNoTracking().Where(g => nodeIds.Contains(g.NodeId)).ToListAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task SetGrantAsync(Grant grant, CancellationToken cancellationToken)
    {
        await using var filyDbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
        await filyDbContext.Database.ExecuteSqlAsync($"""
            insert into fily_grants (node_id, principal_kind, principal_id, access_level)
            values ({grant.NodeId}, {(short)grant.PrincipalKind}, {grant.PrincipalId}, {(short)grant.AccessLevel})
            on conflict (node_id, principal_kind, principal_id) do update set access_level = excluded.access_level
            """, cancellationToken);
    }

    /// <inheritdoc />
    public async Task RemoveGrantAsync(Guid nodeId, PrincipalKind principalKind, string principalId, CancellationToken cancellationToken)
    {
        await using var filyDbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
        await filyDbContext.Grants
            .Where(g => g.NodeId == nodeId && g.PrincipalKind == principalKind && g.PrincipalId == principalId)
            .ExecuteDeleteAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<Node>> GetGrantedNodesAsync(Guid userId, IReadOnlyCollection<string> groups, CancellationToken cancellationToken)
    {
        var userIdText = userId.ToString();
        await using var filyDbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
        return await filyDbContext.Nodes.AsNoTracking()
            .Where(n => filyDbContext.Grants.Any(g => g.NodeId == n.Id
                && ((g.PrincipalKind == PrincipalKind.User && g.PrincipalId == userIdText)
                    || (g.PrincipalKind == PrincipalKind.Group && groups.Contains(g.PrincipalId)))))
            .ToListAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task<ShareLink?> GetShareLinkAsync(string token, CancellationToken cancellationToken)
    {
        await using var filyDbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
        return await filyDbContext.ShareLinks.AsNoTracking().SingleOrDefaultAsync(s => s.Token == token, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<ShareLink>> GetShareLinksAsync(IReadOnlyCollection<Guid> nodeIds, CancellationToken cancellationToken)
    {
        await using var filyDbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
        return await filyDbContext.ShareLinks.AsNoTracking().Where(s => nodeIds.Contains(s.NodeId)).ToListAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task<ShareLink> SetShareLinkAsync(ShareLink shareLink, CancellationToken cancellationToken)
    {
        await using var filyDbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
        var shareLinks = await filyDbContext.ShareLinks.FromSql($"""
            insert into fily_share_links (node_id, token, created_by, created, expires, password_hash)
            values ({shareLink.NodeId}, {shareLink.Token}, {shareLink.CreatedBy}, {shareLink.Created}, {shareLink.Expires}, {shareLink.PasswordHash})
            on conflict (node_id) do update set expires = excluded.expires, password_hash = excluded.password_hash
            returning *
            """).AsNoTracking().ToListAsync(cancellationToken);
        return shareLinks.Single();
    }

    /// <inheritdoc />
    public async Task RemoveShareLinkAsync(Guid nodeId, CancellationToken cancellationToken)
    {
        await using var filyDbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
        await filyDbContext.ShareLinks.Where(s => s.NodeId == nodeId).ExecuteDeleteAsync(cancellationToken);
    }

    private static Task<Node?> FindHomeAsync(FilyDbContext filyDbContext, Guid ownerId, CancellationToken cancellationToken)
    {
        return filyDbContext.Nodes.AsNoTracking().SingleOrDefaultAsync(n => n.ParentId == null && n.OwnerId == ownerId, cancellationToken);
    }

    private static long QuotaLockKey(Guid ownerId)
    {
        // Leases use SHA-256 keys of their names; a clash with these only makes a check wait.
        return BitConverter.ToInt64(ownerId.ToByteArray(), 0);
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
