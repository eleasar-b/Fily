using EByte.Fily.Contracts;
using EByte.Fily.TestPlugins.EventEcho;
using EByte.Splicer;
using Microsoft.Extensions.DependencyInjection;

[assembly: SplicerPlugin("7c3e9a51-2d84-4f6b-a0e7-5b19c8d2f463", "Fily.TestEventEcho", DisplayName = "Event echo, for tests")]

namespace EByte.Fily.TestPlugins.EventEcho;

/// <summary>
/// Answers every event on <see cref="Topic"/> with the same payload on <see cref="ReplyTopic"/>. It
/// never ends its subscriptions itself: tests check that unloading it ends them.
/// </summary>
public sealed class EventEchoPlugin : IPlugin
{
    /// <summary>The topic the plug-in listens on.</summary>
    public const string Topic = "test.echo";

    /// <summary>The topic the plug-in answers on.</summary>
    public const string ReplyTopic = "test.echo.reply";

    /// <inheritdoc />
    public void ConfigureServices(IServiceCollection services)
    {
    }

    /// <inheritdoc />
    public void OnStarted(IServiceProvider serviceProvider)
    {
        var filyStores = serviceProvider.GetRequiredService<IFilyStores>();
        // The subscriptions are dropped on purpose: unloading the plug-in must end them.
        _ = filyStores.Events.Subscribe(Topic, async (eventMessage, cancellationToken) =>
        {
            await filyStores.Events.PublishAsync(ReplyTopic, eventMessage.Payload, cancellationToken);
        });
        _ = filyStores.Events.SubscribeConnected(cancellationToken =>
        {
            return Task.CompletedTask;
        });
    }
}
