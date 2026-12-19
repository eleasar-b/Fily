using EByte.Fily.Contracts.Identity;

namespace EByte.Fily.Host.Tests.Fakes;

/// <summary>A user store in memory, for tests.</summary>
internal sealed class InMemoryUserStore : IUserStore
{
    private readonly Lock _lock = new();
    private readonly Dictionary<Guid, UserAccount> _userAccounts = [];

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

    public Task UpdateSettingsAsync(UserAccount userAccount, CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            _userAccounts[userAccount.Id] = _userAccounts[userAccount.Id] with
            {
                QuotaBytes = userAccount.QuotaBytes,
                IsDisabled = userAccount.IsDisabled,
            };
            return Task.CompletedTask;
        }
    }

    public Task SetLastActiveAsync(Guid userId, DateTimeOffset lastActive, CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            _userAccounts[userId] = _userAccounts[userId] with { LastActive = lastActive };
            return Task.CompletedTask;
        }
    }
}
