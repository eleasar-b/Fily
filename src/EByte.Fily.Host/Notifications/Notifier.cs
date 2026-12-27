using System.Runtime.CompilerServices;
using EByte.Fily.Contracts.Identity;
using EByte.Fily.Contracts.Metadata;
using EByte.Fily.Contracts.Notifications;
using EByte.Splicer;

namespace EByte.Fily.Host.Notifications;

/// <summary>Finds the people a notification is for and hands it to the channels of all plug-ins.</summary>
internal sealed class Notifier : INotifier
{
    private readonly PluginHost _pluginHost;
    private readonly IUserStore _userStore;
    private readonly ILogger<Notifier> _logger;

    /// <summary>Creates the notifier.</summary>
    /// <param name="pluginHost">The plug-in host, for the plug-ins' channels.</param>
    /// <param name="userStore">The accounts.</param>
    /// <param name="logger">Logs what fails.</param>
    public Notifier(PluginHost pluginHost, IUserStore userStore, ILogger<Notifier> logger)
    {
        _pluginHost = pluginHost;
        _userStore = userStore;
        _logger = logger;
    }

    /// <inheritdoc />
    public async Task NotifyAsync(PrincipalKind principalKind, string principalId, Guid? actorId, Notification notification)
    {
        try
        {
            var recipients = (await GetUsersAsync(principalKind, principalId)).Where(u => !u.IsDisabled && u.Id != actorId).ToList();
            if (recipients.Count > 0)
            {
                await Task.WhenAll(_pluginHost.GetServices<INotificationChannel>().Select(c => SendAsync(c, notification, recipients)));
            }
        }
        catch (Exception ex)
        {
            NotificationLog.NotifyFailed(_logger, notification.Code, ex);
        }
    }

    private async Task<IReadOnlyList<UserAccount>> GetUsersAsync(PrincipalKind principalKind, string principalId)
    {
        if (principalKind == PrincipalKind.User)
        {
            return await _userStore.GetUsersAsync([Guid.Parse(principalId)], CancellationToken.None);
        }

        // shortcut: reads every account to find a group's members; give the user store a query for them at about 10,000 accounts.
        var userAccounts = await _userStore.GetAllUsersAsync(CancellationToken.None);
        return [.. userAccounts.Where(u => u.Groups.Contains(principalId, StringComparer.Ordinal))];
    }

    // Holds a plug-in's channel only while the call runs.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private async Task SendAsync(INotificationChannel notificationChannel, Notification notification, IReadOnlyCollection<UserAccount> recipients)
    {
        try
        {
            await notificationChannel.SendAsync(notification, recipients);
        }
        catch (Exception ex)
        {
            // One failing channel must not take the others down.
            NotificationLog.ChannelFailed(_logger, notificationChannel.GetType().Name, notification.Code, ex);
        }
    }
}
