using EByte.Fily.Contracts.Identity;

namespace EByte.Fily.Host.Tests.Fakes;

/// <summary>A user store in memory, for tests.</summary>
internal sealed class InMemoryUserStore : IUserStore
{
    private readonly Lock _lock = new();
    private readonly Dictionary<Guid, UserAccount> _userAccounts = [];
    private readonly Dictionary<Guid, UserSession> _userSessions = [];
    private readonly Dictionary<Guid, StorageWarningLevel> _storageWarningLevels = [];

    public Task<UserAccount> GetOrAddUserAsync(UserAccount userAccount, CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            var stored = _userAccounts.Values.FirstOrDefault(u => u.SignInPluginKey == userAccount.SignInPluginKey && u.ExternalId == userAccount.ExternalId);
            if (stored is null)
            {
                stored = userAccount;
                _userAccounts.Add(stored.Id, stored);
            }

            return Task.FromResult(stored);
        }
    }

    public Task<UserAccount?> GetUserAsync(Guid userId, CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            return Task.FromResult(_userAccounts.GetValueOrDefault(userId));
        }
    }

    public Task<IReadOnlyList<UserAccount>> GetUsersAsync(IReadOnlyCollection<Guid> userIds, CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            return Task.FromResult<IReadOnlyList<UserAccount>>([.. _userAccounts.Values.Where(u => userIds.Contains(u.Id))]);
        }
    }

    public Task<IReadOnlyList<UserAccount>> GetAllUsersAsync(CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            return Task.FromResult<IReadOnlyList<UserAccount>>([.. _userAccounts.Values.OrderBy(u => u.Name, StringComparer.Ordinal)]);
        }
    }

    public Task<IReadOnlyList<UserAccount>> SearchUsersAsync(string query, int limit, CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            return Task.FromResult<IReadOnlyList<UserAccount>>([.. _userAccounts.Values
                .Where(u => u.Name.Contains(query, StringComparison.OrdinalIgnoreCase) || (u.Email?.Contains(query, StringComparison.OrdinalIgnoreCase) ?? false))
                .OrderBy(u => u.Name, StringComparer.Ordinal)
                .Take(limit)]);
        }
    }

    public Task<IReadOnlyList<string>> SearchGroupsAsync(string query, int limit, CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            return Task.FromResult<IReadOnlyList<string>>([.. _userAccounts.Values
                .SelectMany(u => u.Groups)
                .Where(g => g.Contains(query, StringComparison.OrdinalIgnoreCase))
                .Distinct()
                .Order(StringComparer.Ordinal)
                .Take(limit)]);
        }
    }

    public Task UpdateProfileAsync(UserAccount userAccount, CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            _userAccounts[userAccount.Id] = _userAccounts[userAccount.Id] with
            {
                Name = userAccount.Name,
                Email = userAccount.Email,
                Groups = userAccount.Groups,
                IsAdmin = userAccount.IsAdmin,
            };
            return Task.CompletedTask;
        }
    }

    public Task<bool> SetQuotaAsync(Guid userId, Quota quota, CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            if (!_userAccounts.TryGetValue(userId, out var userAccount))
            {
                return Task.FromResult(false);
            }

            _userAccounts[userId] = userAccount with { Quota = quota };
            return Task.FromResult(true);
        }
    }

    public Task<bool> SetDisabledAsync(Guid userId, bool isDisabled, CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            if (!_userAccounts.TryGetValue(userId, out var userAccount))
            {
                return Task.FromResult(false);
            }

            _userAccounts[userId] = userAccount with { IsDisabled = isDisabled };
            return Task.FromResult(true);
        }
    }

    public Task<bool> SetStorageWarningAsync(Guid userId, StorageWarningLevel storageWarningLevel, CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            var raised = storageWarningLevel > _storageWarningLevels.GetValueOrDefault(userId);
            _storageWarningLevels[userId] = storageWarningLevel;
            return Task.FromResult(raised);
        }
    }

    public Task TouchSessionAsync(UserSession userSession, CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            if (!_userSessions.TryGetValue(userSession.Id, out var stored))
            {
                _userSessions.Add(userSession.Id, userSession);
            }
            else if (stored.LastActive < userSession.LastActive)
            {
                _userSessions[userSession.Id] = stored with { LastActive = userSession.LastActive, Client = userSession.Client };
            }

            var userAccount = _userAccounts[userSession.UserId];
            if (userAccount.LastActive < userSession.LastActive)
            {
                _userAccounts[userSession.UserId] = userAccount with { LastActive = userSession.LastActive };
            }

            return Task.CompletedTask;
        }
    }

    public Task<IReadOnlyList<UserSession>> GetSessionsAsync(Guid userId, CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            return Task.FromResult<IReadOnlyList<UserSession>>([.. _userSessions.Values.Where(s => s.UserId == userId).OrderByDescending(s => s.LastActive)]);
        }
    }

    public Task<bool> SessionExistsAsync(Guid sessionId, CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            return Task.FromResult(_userSessions.ContainsKey(sessionId));
        }
    }

    public Task RemoveSessionAsync(Guid sessionId, CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            _userSessions.Remove(sessionId);
            return Task.CompletedTask;
        }
    }

    public Task<int> RemoveIdleSessionsAsync(DateTimeOffset lastActiveBefore, CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            var idle = _userSessions.Values.Where(s => s.LastActive < lastActiveBefore).ToList();
            idle.ForEach(s => _userSessions.Remove(s.Id));
            return Task.FromResult(idle.Count);
        }
    }
}
