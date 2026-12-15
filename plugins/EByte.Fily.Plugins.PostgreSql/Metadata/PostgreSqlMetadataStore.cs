using EByte.Fily.Contracts.Metadata;
using EByte.Fily.Contracts.Uploads;
using EByte.Fily.Plugins.PostgreSql.Data;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace EByte.Fily.Plugins.PostgreSql.Metadata;

/// <summary>
/// The file tree with its trash, grants and share links, the unfinished uploads and the orphaned blobs in PostgreSQL. Unique names are kept by unique
/// indexes, so two pods that add the same name at once cannot both succeed.
/// </summary>
/// <remarks>
/// The queries that walk the tree up or down (descendants, path, ancestors, recent files, search,
/// copy, remove, trash bytes) are recursive common table expressions in raw SQL, because EF Core
/// cannot express recursive CTEs in LINQ yet. Rewrite them in LINQ once it can: that is tracked in
/// https://github.com/dotnet/efcore/issues/26486 (CTEs via a LINQ operator, recursive ones included;
/// backlog). https://github.com/dotnet/efcore/pull/39803 (open) translates only non-recursive CTEs.
/// linq2db was tried and rejected: it picks the first Npgsql assembly in the process, not the one
/// in this plug-in's load context, which breaks with several copies loaded (several pods in one
/// test process, a reload). Materialized paths or trash marks per node were rejected too.
/// </remarks>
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
    public async Task<IReadOnlyDictionary<Guid, int>> GetChildCountsAsync(IReadOnlyCollection<Guid> folderIds, CancellationToken cancellationToken)
    {
        await using var filyDbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
        return await filyDbContext.Nodes.AsNoTracking()
            .Where(n => n.ParentId != null && folderIds.Contains(n.ParentId.Value) && n.Trashed == null)
            .GroupBy(n => n.ParentId!.Value)
            .ToDictionaryAsync(g => g.Key, g => g.Count(), cancellationToken);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<Node>> GetDescendantsAsync(Guid folderId, int limit, CancellationToken cancellationToken)
    {
        await using var filyDbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
        return await filyDbContext.Nodes.FromSql($"""
            with recursive subtree as (
                select * from fily_nodes where parent_id = {folderId} and trashed is null
                union all
                select c.* from fily_nodes c join subtree on c.parent_id = subtree.id where c.trashed is null)
            select * from subtree limit {limit}
            """).AsNoTracking().ToListAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<Node>> GetRecentFilesAsync(IReadOnlyCollection<Guid> nodeIds, int limit, CancellationToken cancellationToken)
    {
        // shortcut: walks every node below the given ones; add a (owner_id, modified) index path if this gets slow on big spaces.
        await using var filyDbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
        var ids = nodeIds.ToArray();
        return await filyDbContext.Nodes.FromSql($"""
            with recursive subtree as (
                select * from fily_nodes where id = any({ids}) and trashed is null
                union
                select c.* from fily_nodes c join subtree on c.parent_id = subtree.id where c.trashed is null)
            select * from subtree where kind = {(short)NodeKind.File} order by modified desc limit {limit}
            """).AsNoTracking().ToListAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<Node>> GetPathAsync(Guid nodeId, CancellationToken cancellationToken)
    {
        await using var filyDbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
        return await GetPathAsync(filyDbContext, nodeId, cancellationToken);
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
            select id, parent_id, owner_id, kind, name, size, blob_id, created, modified, trashed, trashed_by from path
            """).AsNoTracking().ToListAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<Node>> SearchNodesAsync(Guid userId, IReadOnlyCollection<string> groups, string text, int limit, CancellationToken cancellationToken)
    {
        var userIdText = userId.ToString();
        var groupNames = groups.ToArray();
        var pattern = "%" + text.Replace(@"\", @"\\").Replace("%", @"\%").Replace("_", @"\_") + "%";
        await using var filyDbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
        // shortcut: walks every node the person can reach and matches names without an index; fine for spaces of
        // some 100k nodes, switch to a pg_trgm index plus an upward access check (or the full-text plug-in) beyond that.
        return await filyDbContext.Nodes.FromSql($"""
            with recursive roots as (
                select n.* from fily_nodes n where n.owner_id = {userId} and n.parent_id is null
                union
                select n.* from fily_nodes n join fily_grants g on g.node_id = n.id
                where (g.principal_kind = {(short)PrincipalKind.User} and g.principal_id = {userIdText})
                   or (g.principal_kind = {(short)PrincipalKind.Group} and g.principal_id = any({groupNames}))),
            tree as (
                select * from roots where trashed is null
                union
                select c.* from fily_nodes c join tree on c.parent_id = tree.id where c.trashed is null)
            select id, parent_id, owner_id, kind, name, size, blob_id, created, modified, trashed, trashed_by from tree
            where parent_id is not null and name ilike {pattern}
            order by kind, lower(name)
            limit {limit}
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
    public async Task<CopyResult> TryCopySubtreeAsync(
        Guid nodeId, Guid parentId, Guid copyId, string name, DateTimeOffset created, long? quotaBytes, int maxNodes, CancellationToken cancellationToken)
    {
        await using var filyDbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
        await using var dbContextTransaction = await filyDbContext.Database.BeginTransactionAsync(cancellationToken);
        var ownerId = await filyDbContext.Nodes.Where(n => n.Id == parentId).Select(n => n.OwnerId).SingleAsync(cancellationToken);
        var usedBytes = await LockAndGetUsedBytesAsync(filyDbContext, ownerId, created, cancellationToken);

        // The tree with new ids, once: every row of the temporary table knows its copy's id and its copy's parent.
        await filyDbContext.Database.ExecuteSqlAsync($"""
            create temporary table fily_copy on commit drop as
            with recursive tree as (
                select id, {copyId}::uuid as new_id, {parentId}::uuid as new_parent_id, kind, {name}::text as name, size, blob_id, modified
                from fily_nodes where id = {nodeId}
                union all
                select c.id, gen_random_uuid(), tree.new_id, c.kind, c.name, c.size, c.blob_id, c.modified
                from fily_nodes c join tree on c.parent_id = tree.id
                where c.trashed is null)
            select * from tree
            """, cancellationToken);
        var nodeCount = await filyDbContext.Database.SqlQuery<long>($"select count(*) as \"Value\" from fily_copy").SingleAsync(cancellationToken);
        if (nodeCount > maxNodes)
        {
            return CopyResult.TooLarge;
        }

        var copyBytes = await filyDbContext.Database.SqlQuery<long>($"select coalesce(sum(size), 0)::bigint as \"Value\" from fily_copy").SingleAsync(cancellationToken);
        if (usedBytes + copyBytes > quotaBytes)
        {
            return CopyResult.QuotaExceeded;
        }

        try
        {
            // One statement: the foreign key to the parent is checked once all rows are in.
            await filyDbContext.Database.ExecuteSqlAsync($"""
                insert into fily_nodes (id, parent_id, owner_id, kind, name, size, blob_id, created, modified)
                select new_id, new_parent_id, {ownerId}, kind, name, size, blob_id, {created}, modified from fily_copy
                """, cancellationToken);
        }
        catch (Exception ex) when (IsUniqueViolation(ex))
        {
            return CopyResult.NameTaken;
        }

        await filyDbContext.Database.ExecuteSqlAsync($"delete from fily_orphaned_blobs where blob_id in (select blob_id from fily_copy)", cancellationToken);
        await dbContextTransaction.CommitAsync(cancellationToken);
        return CopyResult.Copied;
    }

    /// <inheritdoc />
    public async Task<MoveResult> TryMoveNodeAsync(Guid nodeId, Guid parentId, string name, CancellationToken cancellationToken)
    {
        await using var filyDbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
        await using var dbContextTransaction = await filyDbContext.Database.BeginTransactionAsync(cancellationToken);
        var node = await filyDbContext.Nodes.AsNoTracking().SingleAsync(n => n.Id == nodeId, cancellationToken);
        // With moves in one space one at a time, the check below sees every earlier move, so no cycle can form.
        await LockOwnerAsync(filyDbContext, node.OwnerId, cancellationToken);
        var target = await GetPathAsync(filyDbContext, parentId, cancellationToken);
        if (target.Count == 0 || target[^1].Kind != NodeKind.Folder || target[0].OwnerId != node.OwnerId || target.Any(n => n.Id == nodeId))
        {
            return MoveResult.Refused;
        }

        try
        {
            // Only these two columns: a trash or content change from another pod in the meantime must stay.
            await filyDbContext.Nodes
                .Where(n => n.Id == nodeId)
                .ExecuteUpdateAsync(s => s.SetProperty(n => n.ParentId, parentId).SetProperty(n => n.Name, name), cancellationToken);
        }
        catch (Exception ex) when (IsUniqueViolation(ex))
        {
            return MoveResult.NameTaken;
        }

        await dbContextTransaction.CommitAsync(cancellationToken);
        return MoveResult.Moved;
    }

    /// <inheritdoc />
    public async Task TrashNodeAsync(Guid nodeId, Guid trashedBy, DateTimeOffset trashed, CancellationToken cancellationToken)
    {
        await using var filyDbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
        await filyDbContext.Nodes
            .Where(n => n.Id == nodeId)
            .ExecuteUpdateAsync(s => s.SetProperty(n => n.Trashed, trashed).SetProperty(n => n.TrashedBy, trashedBy), cancellationToken);
    }

    /// <inheritdoc />
    public async Task<bool> TryRestoreNodeAsync(Guid nodeId, string name, CancellationToken cancellationToken)
    {
        await using var filyDbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
        try
        {
            await filyDbContext.Nodes
                .Where(n => n.Id == nodeId)
                .ExecuteUpdateAsync(s => s.SetProperty(n => n.Name, name).SetProperty(n => n.Trashed, (DateTimeOffset?)null).SetProperty(n => n.TrashedBy, (Guid?)null), cancellationToken);
            return true;
        }
        catch (Exception ex) when (IsUniqueViolation(ex))
        {
            return false;
        }
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<Node>> GetTrashAsync(Guid userId, CancellationToken cancellationToken)
    {
        await using var filyDbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
        return await filyDbContext.Nodes.AsNoTracking()
            .Where(n => n.Trashed != null && (n.OwnerId == userId || n.TrashedBy == userId))
            .ToListAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<Node>> GetExpiredTrashAsync(DateTimeOffset trashedBefore, int limit, CancellationToken cancellationToken)
    {
        await using var filyDbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
        return await filyDbContext.Nodes.AsNoTracking()
            .Where(n => n.Trashed <= trashedBefore)
            .OrderBy(n => n.Trashed)
            .Take(limit)
            .ToListAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task RemoveNodeAsync(Guid nodeId, DateTimeOffset orphaned, CancellationToken cancellationToken)
    {
        await using var filyDbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
        // One statement: the final insert still sees the removed nodes, so it only counts nodes outside the subtree.
        await filyDbContext.Database.ExecuteSqlAsync($"""
            with recursive subtree as (
                select id, blob_id from fily_nodes where id = {nodeId}
                union all
                select c.id, c.blob_id from fily_nodes c join subtree on c.parent_id = subtree.id),
            removed as (delete from fily_nodes where id in (select id from subtree) returning blob_id)
            insert into fily_orphaned_blobs (blob_id, orphaned)
            select distinct r.blob_id, {orphaned}::timestamptz from removed r
            where r.blob_id is not null
                and not exists (select 1 from fily_nodes n where n.blob_id = r.blob_id and n.id not in (select id from subtree))
            on conflict (blob_id) do nothing
            """, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<string>> GetOrphanedBlobsAsync(DateTimeOffset orphanedBefore, int limit, CancellationToken cancellationToken)
    {
        await using var filyDbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
        return await filyDbContext.OrphanedBlobs
            .Where(o => o.Orphaned <= orphanedBefore && !filyDbContext.Nodes.Any(n => n.BlobId == o.BlobId))
            .OrderBy(o => o.Orphaned)
            .Select(o => o.BlobId)
            .Take(limit)
            .ToListAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task RemoveOrphanedBlobAsync(string blobId, CancellationToken cancellationToken)
    {
        await using var filyDbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
        // One statement: the thumbnail's blob takes the deleted blob's place in the queue.
        await filyDbContext.Database.ExecuteSqlAsync($"""
            with forgotten as (delete from fily_orphaned_blobs where blob_id = {blobId} returning orphaned),
            thumbnail as (delete from fily_thumbnails where blob_id = {blobId} returning thumbnail_blob_id)
            insert into fily_orphaned_blobs (blob_id, orphaned)
            select t.thumbnail_blob_id, coalesce((select orphaned from forgotten), now()) from thumbnail t
            where t.thumbnail_blob_id is not null
            on conflict (blob_id) do nothing
            """, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<BlobThumbnail?> GetThumbnailAsync(string blobId, CancellationToken cancellationToken)
    {
        await using var filyDbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
        return await filyDbContext.Thumbnails.AsNoTracking().SingleOrDefaultAsync(t => t.BlobId == blobId, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<bool> SetThumbnailAsync(BlobThumbnail blobThumbnail, DateTimeOffset orphaned, CancellationToken cancellationToken)
    {
        await using var filyDbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
        // One statement: "old" sees the row as it was before. Only while a node uses the blob: once it is
        // orphaned, its cleanup would never see a later thumbnail.
        // shortcut: two pods recording the first thumbnail of a blob at the same moment leave one thumbnail blob behind; rare and small.
        var recorded = await filyDbContext.Database.SqlQuery<int>($"""
            with old as (select thumbnail_blob_id from fily_thumbnails where blob_id = {blobThumbnail.BlobId} for update),
            recorded as (
                insert into fily_thumbnails (blob_id, thumbnail_blob_id, content_type, generators)
                select {blobThumbnail.BlobId}, {blobThumbnail.ThumbnailBlobId}, {blobThumbnail.ContentType}, {blobThumbnail.Generators}
                where exists (select 1 from fily_nodes where blob_id = {blobThumbnail.BlobId})
                on conflict (blob_id) do update set thumbnail_blob_id = excluded.thumbnail_blob_id,
                    content_type = excluded.content_type, generators = excluded.generators
                returning blob_id),
            orphaned as (
                insert into fily_orphaned_blobs (blob_id, orphaned)
                select o.thumbnail_blob_id, {orphaned}::timestamptz from old o
                where o.thumbnail_blob_id is not null and exists (select 1 from recorded)
                on conflict (blob_id) do nothing)
            select count(*)::int as "Value" from recorded
            """).ToListAsync(cancellationToken);
        return recorded.Single() == 1;
    }

    /// <inheritdoc />
    public async Task<bool> TryAddUploadSessionAsync(UploadSession uploadSession, long? quotaBytes, CancellationToken cancellationToken)
    {
        await using var filyDbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
        await using var dbContextTransaction = await filyDbContext.Database.BeginTransactionAsync(cancellationToken);
        if (quotaBytes is not null)
        {
            var usedBytes = await LockAndGetUsedBytesAsync(filyDbContext, uploadSession.OwnerId, uploadSession.Created, cancellationToken);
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
    public async Task<bool> TryCompleteReplacementAsync(Guid uploadSessionId, Guid fileId, string blobId, long size, DateTimeOffset modified, CancellationToken cancellationToken)
    {
        await using var filyDbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
        // One statement: all parts see the rows as they were before it, so "old" still holds the replaced blob.
        var replaced = await filyDbContext.Database.SqlQuery<int>($"""
            with old as (select blob_id from fily_nodes where id = {fileId} and blob_id is not null for update),
            replaced as (update fily_nodes set blob_id = {blobId}, size = {size}, modified = {modified} where id in (select {fileId} from old) returning id),
            session as (delete from fily_upload_sessions where id = {uploadSessionId} and exists (select 1 from replaced)),
            orphaned as (
                insert into fily_orphaned_blobs (blob_id, orphaned)
                select o.blob_id, {modified}::timestamptz from old o
                where exists (select 1 from replaced)
                    and not exists (select 1 from fily_nodes n where n.blob_id = o.blob_id and n.id <> {fileId})
                on conflict (blob_id) do nothing)
            select count(*)::int as "Value" from replaced
            """).ToListAsync(cancellationToken);
        // Not composed: PostgreSQL allows data-modifying WITH only at the top level.
        return replaced.Single() == 1;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyDictionary<Guid, StorageUsage>> GetStorageUsageAsync(IReadOnlyCollection<Guid>? ownerIds, DateTimeOffset now, CancellationToken cancellationToken)
    {
        // Counted as LockAndGetUsedBytesAsync counts for the quota: every node plus uploads still going.
        var since = now - UploadSession.Lifetime;
        await using var filyDbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
        var nodes = filyDbContext.Nodes.AsQueryable();
        var uploadSessions = filyDbContext.UploadSessions.Where(u => u.LastActivity > since);

        // Only the top node of a trashed folder is marked; its contents belong to the same owner, so the
        // owner filter goes into the start rows, where PostgreSQL can use it (outside the CTE it cannot).
        // UNION, not UNION ALL: a node trashed before its folder is counted once.
        var ids = ownerIds?.ToArray();
        var trashed = filyDbContext.Database.SqlQuery<OwnerBytes>($"""
            with recursive trashed as (
                select id, owner_id, size from fily_nodes where trashed is not null and ({ids}::uuid[] is null or owner_id = any({ids}::uuid[]))
                union
                select c.id, c.owner_id, c.size from fily_nodes c join trashed t on c.parent_id = t.id)
            select owner_id as "OwnerId", coalesce(sum(size), 0)::bigint as "Bytes" from trashed group by owner_id
            """);
        if (ownerIds is not null)
        {
            nodes = nodes.Where(n => ownerIds.Contains(n.OwnerId));
            uploadSessions = uploadSessions.Where(u => ownerIds.Contains(u.OwnerId));
        }

        var allBytes = await nodes.GroupBy(n => n.OwnerId).Select(g => new { OwnerId = g.Key, Bytes = g.Sum(n => n.Size) }).ToDictionaryAsync(o => o.OwnerId, o => o.Bytes, cancellationToken);
        var uploadBytes = await uploadSessions.GroupBy(u => u.OwnerId).Select(g => new { OwnerId = g.Key, Bytes = g.Sum(u => u.Length) }).ToDictionaryAsync(o => o.OwnerId, o => o.Bytes, cancellationToken);
        var trashBytes = await trashed.ToDictionaryAsync(o => o.OwnerId, o => o.Bytes, cancellationToken);
        return allBytes.Keys.Union(uploadBytes.Keys).ToDictionary(
            o => o,
            o =>
            {
                var trash = trashBytes.GetValueOrDefault(o);
                return new StorageUsage(allBytes.GetValueOrDefault(o) - trash, trash, uploadBytes.GetValueOrDefault(o));
            });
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

    private static async Task<IReadOnlyList<Node>> GetPathAsync(FilyDbContext filyDbContext, Guid nodeId, CancellationToken cancellationToken)
    {
        var path = await filyDbContext.Nodes.FromSql($"""
            with recursive path as (
                select n.*, 0 as depth from fily_nodes n where n.id = {nodeId}
                union all
                select p.*, path.depth + 1 from fily_nodes p join path on p.id = path.parent_id)
            select id, parent_id, owner_id, kind, name, size, blob_id, created, modified, trashed, trashed_by from path order by depth desc
            """).AsNoTracking().ToListAsync(cancellationToken);
        return path;
    }

    private static Task<Node?> FindHomeAsync(FilyDbContext filyDbContext, Guid ownerId, CancellationToken cancellationToken)
    {
        return filyDbContext.Nodes.AsNoTracking().SingleOrDefaultAsync(n => n.ParentId == null && n.OwnerId == ownerId, cancellationToken);
    }

    private static async Task<long> LockAndGetUsedBytesAsync(FilyDbContext filyDbContext, Guid ownerId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        await LockOwnerAsync(filyDbContext, ownerId, cancellationToken);
        // Expired sessions may still be here until the host's hourly cleanup removes them.
        var since = now - UploadSession.Lifetime;
        return await filyDbContext.Nodes.Where(n => n.OwnerId == ownerId).SumAsync(n => n.Size, cancellationToken)
            + await filyDbContext.UploadSessions.Where(u => u.OwnerId == ownerId && u.LastActivity > since).SumAsync(u => u.Length, cancellationToken);
    }

    private static async Task LockOwnerAsync(FilyDbContext filyDbContext, Guid ownerId, CancellationToken cancellationToken)
    {
        // Quota checks and moves in one owner's space run one at a time, on every pod; the lock ends with the transaction.
        // Leases use SHA-256 keys of their names; a clash with these only makes a check wait.
        var lockKey = BitConverter.ToInt64(ownerId.ToByteArray(), 0);
        await filyDbContext.Database.ExecuteSqlAsync($"select pg_advisory_xact_lock({lockKey})", cancellationToken);
    }

    private static bool IsUniqueViolation(Exception exception)
    {
        return (exception as PostgresException ?? exception.InnerException as PostgresException)?.SqlState == PostgresErrorCodes.UniqueViolation;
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
