using EByte.Fily.Contracts.Identity;
using EByte.Fily.Plugins.PostgreSql.Data;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace EByte.Fily.Plugins.PostgreSql.Users;

/// <summary>
/// The accounts in PostgreSQL. A unique index on sign-in plug-in and external id keeps one account per person,
/// even when two pods see a new person at once.
/// </summary>
internal sealed class PostgreSqlUserStore : IUserStore
{
    private readonly IDbContextFactory<FilyDbContext> _dbContextFactory;

    /// <summary>Creates the store.</summary>
    /// <param name="dbContextFactory">Creates a context per operation.</param>
    public PostgreSqlUserStore(IDbContextFactory<FilyDbContext> dbContextFactory)
    {
        _dbContextFactory = dbContextFactory;
    }

    /// <inheritdoc />
    public async Task<UserAccount> GetOrAddUserAsync(UserAccount userAccount, CancellationToken cancellationToken)
    {
        await using var filyDbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
        var stored = await FindAsync(filyDbContext, userAccount, cancellationToken);
        if (stored is not null)
        {
            return stored;
        }

        filyDbContext.Users.Add(userAccount);
        try
        {
            await filyDbContext.SaveChangesAsync(cancellationToken);
            return userAccount;
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            // Another pod added the person at the same time.
            filyDbContext.ChangeTracker.Clear();
            return (await FindAsync(filyDbContext, userAccount, cancellationToken))!;
        }
    }

    /// <inheritdoc />
    public async Task<UserAccount?> GetUserAsync(Guid userId, CancellationToken cancellationToken)
    {
        await using var filyDbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
        return await filyDbContext.Users.AsNoTracking().SingleOrDefaultAsync(u => u.Id == userId, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<UserAccount>> GetUsersAsync(IReadOnlyCollection<Guid> userIds, CancellationToken cancellationToken)
    {
        await using var filyDbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
        return await filyDbContext.Users.AsNoTracking().Where(u => userIds.Contains(u.Id)).ToListAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<UserAccount>> GetAllUsersAsync(CancellationToken cancellationToken)
    {
        // shortcut: no paging; add it when deployments reach thousands of accounts.
        await using var filyDbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
        return await filyDbContext.Users.AsNoTracking().OrderBy(u => u.Name).ToListAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<UserAccount>> SearchUsersAsync(string query, int limit, CancellationToken cancellationToken)
    {
        var pattern = ContainsPattern(query);
        await using var filyDbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
        return await filyDbContext.Users.AsNoTracking()
            .Where(u => EF.Functions.ILike(u.Name, pattern) || (u.Email != null && EF.Functions.ILike(u.Email, pattern)))
            .OrderBy(u => u.Name)
            .Take(limit)
            .ToListAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<string>> SearchGroupsAsync(string query, int limit, CancellationToken cancellationToken)
    {
        var pattern = ContainsPattern(query);
        await using var filyDbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
        return await filyDbContext.Users
            .SelectMany(u => u.Groups)
            .Where(g => EF.Functions.ILike(g, pattern))
            .Distinct()
            .OrderBy(g => g)
            .Take(limit)
            .ToListAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task UpdateProfileAsync(UserAccount userAccount, CancellationToken cancellationToken)
    {
        await using var filyDbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
        await filyDbContext.Users
            .Where(u => u.Id == userAccount.Id)
            .ExecuteUpdateAsync(
                s => s.SetProperty(u => u.Name, userAccount.Name)
                    .SetProperty(u => u.Email, userAccount.Email)
                    .SetProperty(u => u.Groups, userAccount.Groups)
                    .SetProperty(u => u.IsAdmin, userAccount.IsAdmin),
                cancellationToken);
    }

    /// <inheritdoc />
    public async Task<bool> SetQuotaAsync(Guid userId, Quota quota, CancellationToken cancellationToken)
    {
        await using var filyDbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
        return await filyDbContext.Users
            .Where(u => u.Id == userId)
            .ExecuteUpdateAsync(s => s.SetProperty(u => u.Quota, quota), cancellationToken) > 0;
    }

    /// <inheritdoc />
    public async Task<bool> SetDisabledAsync(Guid userId, bool isDisabled, CancellationToken cancellationToken)
    {
        await using var filyDbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
        return await filyDbContext.Users
            .Where(u => u.Id == userId)
            .ExecuteUpdateAsync(s => s.SetProperty(u => u.IsDisabled, isDisabled), cancellationToken) > 0;
    }

    /// <inheritdoc />
    public async Task<bool> SetStorageWarningAsync(Guid userId, StorageWarningLevel storageWarningLevel, CancellationToken cancellationToken)
    {
        await using var filyDbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
        var userAccounts = filyDbContext.Users.Where(u => u.Id == userId);
        // The condition and the change are one statement, so only one of several callers raises the level.
        var raised = await userAccounts
            .Where(u => EF.Property<StorageWarningLevel>(u, FilyDbContext.StorageWarningProperty) < storageWarningLevel)
            .ExecuteUpdateAsync(s => s.SetProperty(u => EF.Property<StorageWarningLevel>(u, FilyDbContext.StorageWarningProperty), storageWarningLevel), cancellationToken) > 0;
        if (!raised)
        {
            await userAccounts
                .Where(u => EF.Property<StorageWarningLevel>(u, FilyDbContext.StorageWarningProperty) > storageWarningLevel)
                .ExecuteUpdateAsync(s => s.SetProperty(u => EF.Property<StorageWarningLevel>(u, FilyDbContext.StorageWarningProperty), storageWarningLevel), cancellationToken);
        }

        return raised;
    }

    /// <inheritdoc />
    public async Task TouchSessionAsync(UserSession userSession, CancellationToken cancellationToken)
    {
        await using var filyDbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
        var updated = await filyDbContext.UserSessions
            .Where(s => s.Id == userSession.Id && s.LastActive < userSession.LastActive)
            .ExecuteUpdateAsync(s => s.SetProperty(u => u.LastActive, userSession.LastActive).SetProperty(u => u.Client, userSession.Client), cancellationToken);
        if (updated == 0)
        {
            filyDbContext.UserSessions.Add(userSession);
            try
            {
                await filyDbContext.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
            {
                // It exists already with a later time, or another pod added it at the same time.
            }
        }

        await filyDbContext.Users
            .Where(u => u.Id == userSession.UserId && u.LastActive < userSession.LastActive)
            .ExecuteUpdateAsync(s => s.SetProperty(u => u.LastActive, userSession.LastActive), cancellationToken);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<UserSession>> GetSessionsAsync(Guid userId, CancellationToken cancellationToken)
    {
        await using var filyDbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
        return await filyDbContext.UserSessions.AsNoTracking().Where(s => s.UserId == userId).OrderByDescending(s => s.LastActive).ToListAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task<bool> SessionExistsAsync(Guid sessionId, CancellationToken cancellationToken)
    {
        await using var filyDbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
        return await filyDbContext.UserSessions.AnyAsync(s => s.Id == sessionId, cancellationToken);
    }

    /// <inheritdoc />
    public async Task RemoveSessionAsync(Guid sessionId, CancellationToken cancellationToken)
    {
        await using var filyDbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
        await filyDbContext.UserSessions.Where(s => s.Id == sessionId).ExecuteDeleteAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task<int> RemoveIdleSessionsAsync(DateTimeOffset lastActiveBefore, CancellationToken cancellationToken)
    {
        await using var filyDbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
        return await filyDbContext.UserSessions.Where(s => s.LastActive < lastActiveBefore).ExecuteDeleteAsync(cancellationToken);
    }

    private static Task<UserAccount?> FindAsync(FilyDbContext filyDbContext, UserAccount userAccount, CancellationToken cancellationToken)
    {
        return filyDbContext.Users.AsNoTracking().SingleOrDefaultAsync(u => u.SignInPluginKey == userAccount.SignInPluginKey && u.ExternalId == userAccount.ExternalId, cancellationToken);
    }

    private static string ContainsPattern(string query)
    {
        return "%" + query.Replace(@"\", @"\\", StringComparison.Ordinal).Replace("%", @"\%", StringComparison.Ordinal).Replace("_", @"\_", StringComparison.Ordinal) + "%";
    }
}
