using EByte.Fily.Contracts.Messaging;
using EByte.Splicer;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Xunit;

namespace EByte.Fily.Host.Tests;

/// <summary>
/// The event bus: the contract's rules, the PostgreSQL bus across pods and after a lost connection,
/// and subscriptions that end when their plug-in is unloaded. The PostgreSQL tests share this class,
/// so they run one after another: one of them ends every listening connection.
/// </summary>
public sealed class EventBusTests : IDisposable
{
    private const string EventEchoPluginKey = "EByte.Fily.Tests.EventEcho";
    private const string EchoTopic = "test.echo";
    private const string EchoReplyTopic = "test.echo.reply";
    private static readonly TimeSpan _timeout = TimeSpan.FromSeconds(30);

    private readonly string _workDirectory = Directory.CreateTempSubdirectory("fily-tests-").FullName;

    /// <summary>Topics, payload size and JSON are checked before an event goes out.</summary>
    [Fact]
    public async Task RejectsInvalidEvents()
    {
        await using var filyTestServer = new FilyTestServer();
        var eventBus = filyTestServer.Services.GetRequiredService<IEventBus>();

        await AssertRejectedAsync(eventBus, "test.too-large", Json(new string('x', EventBusRules.MaxPayloadBytes)), "at most 4096");
        await AssertRejectedAsync(eventBus, "test.not-json", "not json", "not valid JSON");
        await AssertRejectedAsync(eventBus, "Test.Upper", "{}", "is invalid");
        await AssertRejectedAsync(eventBus, "test..empty", "{}", "is invalid");
        await AssertRejectedAsync(eventBus, "test.*", "{}", "is invalid");
    }

    /// <summary>A plug-in's subscriptions end when it is unloaded, and the bus keeps nothing of it.</summary>
    [Fact]
    public async Task EndsAPluginsSubscriptionsWhenItIsUnloaded()
    {
        var pluginDirectory = TestPlugins.CopyTo(Path.Combine(_workDirectory, "plugins"), TestPlugins.Files, TestPlugins.EventEcho);
        await using var filyTestServer = new FilyTestServer(pluginDirectory, new Dictionary<string, string>(), fakeMetadataAndLeases: true, fakeBlobs: true);
        var eventBus = filyTestServer.Services.GetRequiredService<IEventBus>();
        var reply = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var subscription = eventBus.Subscribe(EchoReplyTopic, (eventMessage, _) =>
        {
            reply.TrySetResult(eventMessage.Payload);
            return Task.CompletedTask;
        });

        await eventBus.PublishAsync(EchoTopic, """{"n":1}""", CancellationToken.None);
        Assert.Equal("""{"n":1}""", await reply.Task.WaitAsync(_timeout));
        // The echo plug-in's two, the test's, and the host's two each for plug-in changes and browser events.
        Assert.Equal(3 + 4, filyTestServer.EventBus.SubscriptionCount);

        await Task.Yield();
        var unloadResult = filyTestServer.Services.GetRequiredService<PluginHost>().Unload(EventEchoPluginKey);

        Assert.Equal(1 + 4, filyTestServer.EventBus.SubscriptionCount);
        Assert.True(unloadResult.WaitForCollection(TimeSpan.FromSeconds(10)), string.Join(Environment.NewLine, unloadResult.DiagnoseLeaks()));
    }

    /// <summary>Two pods on the same database get each other's events, and their own.</summary>
    [PostgreSqlFact]
    public async Task DeliversEventsToEveryPod()
    {
        await using var firstPod = PostgreSqlPod(TestPlugins.PostgreSql);
        await using var secondPod = PostgreSqlPod(TestPlugins.PostgreSql);
        var firstBus = firstPod.Services.GetRequiredService<IEventBus>();
        var secondBus = secondPod.Services.GetRequiredService<IEventBus>();
        var topic = UniqueTopic();
        using var firstInbox = new Inbox(firstBus, topic);
        using var secondInbox = new Inbox(secondBus, topic);
        await WaitUntilListeningAsync(firstBus, secondBus);
        await WaitUntilListeningAsync(secondBus, firstBus);

        await firstBus.PublishAsync(topic, """{"from":"first"}""", CancellationToken.None);
        await secondBus.PublishAsync(topic, """{"from":"second"}""", CancellationToken.None);

        Assert.Equal(["""{"from":"first"}""", """{"from":"second"}"""], await secondInbox.TakeAsync(2));
        Assert.Equal(["""{"from":"first"}""", """{"from":"second"}"""], await firstInbox.TakeAsync(2));
    }

    /// <summary>
    /// When the database ends the listening connection, the bus connects again, raises the connected
    /// signal, and events flow again.
    /// </summary>
    [PostgreSqlFact]
    public async Task SignalsWhenItHasReconnected()
    {
        await using var pod = PostgreSqlPod(TestPlugins.PostgreSql);
        var eventBus = pod.Services.GetRequiredService<IEventBus>();
        var connectedCount = 0;
        var reconnected = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var connectedBeforeLoss = int.MaxValue;
        using var connectedSubscription = eventBus.SubscribeConnected(_ =>
        {
            if (Interlocked.Increment(ref connectedCount) > Volatile.Read(ref connectedBeforeLoss))
            {
                reconnected.TrySetResult();
            }

            return Task.CompletedTask;
        });
        await WaitUntilListeningAsync(eventBus, eventBus);
        Volatile.Write(ref connectedBeforeLoss, Volatile.Read(ref connectedCount));

        await using (var npgsqlConnection = new NpgsqlConnection(PostgreSqlFactAttribute.ConnectionString))
        {
            await npgsqlConnection.OpenAsync();
            await using var npgsqlCommand = new NpgsqlCommand(
                "select pg_terminate_backend(pid) from pg_stat_activity where application_name = 'fily-event-bus'", npgsqlConnection);
            await npgsqlCommand.ExecuteNonQueryAsync();
        }

        await reconnected.Task.WaitAsync(_timeout);
        Assert.True(Volatile.Read(ref connectedCount) > connectedBeforeLoss);
        await WaitUntilListeningAsync(eventBus, eventBus);
    }

    /// <summary>A handler that throws neither ends its subscription nor stops the events for other handlers.</summary>
    [PostgreSqlFact]
    public async Task KeepsDeliveringWhenAHandlerThrows()
    {
        await using var pod = PostgreSqlPod(TestPlugins.PostgreSql);
        var eventBus = pod.Services.GetRequiredService<IEventBus>();
        var topic = UniqueTopic();
        var throwCount = 0;
        using var throwingSubscription = eventBus.Subscribe(topic, (_, _) =>
        {
            Interlocked.Increment(ref throwCount);
            throw new InvalidOperationException("A broken handler.");
        });
        using var inbox = new Inbox(eventBus, topic);
        await WaitUntilListeningAsync(eventBus, eventBus);

        await eventBus.PublishAsync(topic, """{"n":1}""", CancellationToken.None);
        await eventBus.PublishAsync(topic, """{"n":2}""", CancellationToken.None);

        Assert.Equal(["""{"n":1}""", """{"n":2}"""], await inbox.TakeAsync(2));
        Assert.Equal(2, Volatile.Read(ref throwCount));
    }

    /// <summary>The largest payload the contract allows fits into NOTIFY; a larger one is refused with a clear message.</summary>
    [PostgreSqlFact]
    public async Task CarriesTheLargestPayloadAndRefusesLargerOnes()
    {
        await using var pod = PostgreSqlPod(TestPlugins.PostgreSql);
        var eventBus = pod.Services.GetRequiredService<IEventBus>();
        var topic = UniqueTopic();
        using var inbox = new Inbox(eventBus, topic);
        await WaitUntilListeningAsync(eventBus, eventBus);

        // Two bytes per character in UTF-8, plus the quotes: exactly the limit.
        var largest = Json(new string('ä', (EventBusRules.MaxPayloadBytes - 2) / 2));
        await eventBus.PublishAsync(topic, largest, CancellationToken.None);

        Assert.Equal([largest], await inbox.TakeAsync(1));
        await AssertRejectedAsync(eventBus, topic, Json(new string('ä', EventBusRules.MaxPayloadBytes / 2)), "at most 4096");
    }

    /// <summary>The PostgreSQL bus keeps nothing of an unloaded plug-in that subscribed to it.</summary>
    [PostgreSqlFact]
    public async Task EndsAPluginsSubscriptionsOnThePostgreSqlBusWhenItIsUnloaded()
    {
        await using var pod = PostgreSqlPod(TestPlugins.PostgreSql);
        var pluginHost = pod.Services.GetRequiredService<PluginHost>();

        // Loaded after the database plug-in, whose bus it subscribes to when it starts.
        pluginHost.Load(Path.Combine(TestPlugins.CopyTo(Path.Combine(_workDirectory, "features"), TestPlugins.EventEcho), TestPlugins.EventEcho));
        var eventBus = pod.Services.GetRequiredService<IEventBus>();
        using var inbox = new Inbox(eventBus, EchoReplyTopic);
        await WaitUntilListeningAsync(eventBus, eventBus);
        await eventBus.PublishAsync(EchoTopic, """{"n":2}""", CancellationToken.None);
        Assert.Equal(["""{"n":2}"""], await inbox.TakeAsync(1));

        await Task.Yield();
        var unloadResult = pluginHost.Unload(EventEchoPluginKey);

        Assert.True(unloadResult.WaitForCollection(TimeSpan.FromSeconds(10)), string.Join(Environment.NewLine, unloadResult.DiagnoseLeaks()));
    }

    /// <inheritdoc />
    public void Dispose()
    {
        Directory.Delete(_workDirectory, recursive: true);
    }

    private static async Task AssertRejectedAsync(IEventBus eventBus, string topic, string payload, string message)
    {
        var argumentException = await Assert.ThrowsAsync<ArgumentException>(() => eventBus.PublishAsync(topic, payload, CancellationToken.None));
        Assert.Contains(message, argumentException.Message, StringComparison.Ordinal);
    }

    // The bus listens from its first use on, which takes a moment: publish until the receiver hears it.
    private static async Task WaitUntilListeningAsync(IEventBus publisher, IEventBus receiver)
    {
        var topic = UniqueTopic();
        using var inbox = new Inbox(receiver, topic);
        using var cancellationTokenSource = new CancellationTokenSource(_timeout);
        while (!await inbox.WaitAsync(TimeSpan.FromMilliseconds(200)))
        {
            await publisher.PublishAsync(topic, "{}", cancellationTokenSource.Token);
        }
    }

    private static string UniqueTopic()
    {
        return "test." + Guid.NewGuid().ToString("N");
    }

    private static string Json(string text)
    {
        return "\"" + text + "\"";
    }

    private FilyTestServer PostgreSqlPod(params string[] pluginNames)
    {
        var pluginDirectory = TestPlugins.CopyTo(Path.Combine(_workDirectory, "plugins"), pluginNames);
        var settings = new Dictionary<string, string>
        {
            ["Fily:PostgreSql:ConnectionString"] = PostgreSqlFactAttribute.ConnectionString ?? string.Empty,
        };
        return new FilyTestServer(pluginDirectory, settings, fakeMetadataAndLeases: false, fakeBlobs: true);
    }
}
