using EByte.Fily.Contracts.Identity;
using Xunit;

namespace EByte.Fily.Host.Tests;

/// <summary>
/// Two sessions of one person, checked against a user store: the fake and the PostgreSQL plug-in
/// must record sessions the same way.
/// </summary>
internal static class SessionScenario
{
    /// <summary>Records sessions and checks what the store keeps.</summary>
    /// <param name="userStore">The store to check.</param>
    /// <returns>A task that completes when the checks pass.</returns>
    public static async Task AssertTracksSessionsAsync(IUserStore userStore)
    {
        // Long ago, so removing idle sessions finds only these ones in a shared database.
        var start = new DateTimeOffset(2000, 1, 1, 8, 0, 0, TimeSpan.Zero);
        var userAccount = await userStore.GetOrAddUserAsync(
            new UserAccount(Guid.NewGuid(), "test", "ada-" + Guid.NewGuid().ToString("N"), "Ada", null, [], false, false, Quota.Default, start, start),
            CancellationToken.None);
        var laptop = Guid.NewGuid();
        var phone = Guid.NewGuid();

        await TouchAsync(userStore, laptop, userAccount.Id, start, "Firefox");
        await TouchAsync(userStore, laptop, userAccount.Id, start.AddHours(1), "Firefox 2");
        await TouchAsync(userStore, phone, userAccount.Id, start.AddMinutes(30), "Safari");
        await TouchAsync(userStore, phone, userAccount.Id, start.AddMinutes(10), "late write from another pod");
        var sessions = await userStore.GetSessionsAsync(userAccount.Id, CancellationToken.None);
        var stored = await userStore.GetUserAsync(userAccount.Id, CancellationToken.None);
        var removed = await userStore.RemoveIdleSessionsAsync(start.AddMinutes(45), CancellationToken.None);
        var remaining = await userStore.GetSessionsAsync(userAccount.Id, CancellationToken.None);
        var laptopExisted = await userStore.SessionExistsAsync(laptop, CancellationToken.None);
        await userStore.RemoveSessionAsync(laptop, CancellationToken.None);

        Assert.Equal(
            [(laptop, start, start.AddHours(1), "Firefox 2"), (phone, start.AddMinutes(30), start.AddMinutes(30), "Safari")],
            sessions.Select(s => (s.Id, s.Created, s.LastActive, s.Client)));
        Assert.Equal(start.AddHours(1), stored!.LastActive);
        Assert.Equal((1, laptop), (removed, Assert.Single(remaining).Id));
        Assert.True(laptopExisted);
        Assert.False(await userStore.SessionExistsAsync(laptop, CancellationToken.None));
        Assert.Empty(await userStore.GetSessionsAsync(userAccount.Id, CancellationToken.None));
    }

    private static Task TouchAsync(IUserStore userStore, Guid sessionId, Guid userId, DateTimeOffset now, string client)
    {
        return userStore.TouchSessionAsync(new UserSession(sessionId, userId, now, now, client), CancellationToken.None);
    }
}
