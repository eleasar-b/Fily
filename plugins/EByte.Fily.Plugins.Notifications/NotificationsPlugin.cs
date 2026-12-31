using EByte.Fily.Contracts.Notifications;
using EByte.Fily.Plugins.Notifications;
using EByte.Fily.Plugins.Notifications.Storage;
using EByte.Splicer;
using EByte.Splicer.AspNetCore;
using Microsoft.Extensions.DependencyInjection;

[assembly: SplicerPlugin("8b2e6f14-93c7-4d5a-a1f8-0c7d3e9b4a62", "EByte.Fily.Notifications", DisplayName = "Notifications")]
[assembly: SplicerWebPlugin(FrontendEntry = "index.js")]

namespace EByte.Fily.Plugins.Notifications;

/// <summary>
/// Keeps each person's notifications, with their HTTP API below <c>/api/ebyte.fily.notifications</c>, and tells the
/// person's open tabs when they change. Its frontend is the bell in the top bar.
/// </summary>
public sealed class NotificationsPlugin : IPlugin
{
    /// <inheritdoc />
    public void ConfigureServices(IServiceCollection services)
    {
        services.AddSingleton<NotificationStore>();
        services.AddSingleton<INotificationChannel, StoredNotificationChannel>();
        services.AddSingleton<NotificationCleanup>();
    }

    /// <inheritdoc />
    public void OnStarted(IServiceProvider serviceProvider)
    {
        serviceProvider.GetRequiredService<NotificationCleanup>().Start();
    }
}
