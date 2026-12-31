using System.Text;
using System.Threading.Channels;
using EByte.Fily.Contracts.Messaging;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace EByte.Fily.Plugins.PostgreSql.Messaging;

/// <summary>
/// The event bus on PostgreSQL's LISTEN and NOTIFY, so a deployment needs no further service. Each
/// pod keeps one connection of its own open that listens on one channel; events are published with
/// <c>pg_notify</c> on a pooled connection, in a transaction of their own.
/// </summary>
/// <remarks>
/// A broken listening connection is noticed by a keepalive query every few seconds and by TCP
/// keepalives, then opened again with a growing delay (1 s up to 30 s). Each time it is up again,
/// the connected handlers run, since PostgreSQL drops notifications for sessions that are gone.
/// The bus starts listening when it is first used, so a pod that runs another bus keeps no
/// connection open for this one.
/// </remarks>
internal sealed class PostgreSqlEventBus : IEventBus, IAsyncDisposable
{
    /// <summary>The PostgreSQL channel that carries every event.</summary>
    public const string ChannelName = "fily_events";

    /// <summary>The application name of the listening connection, to find it in <c>pg_stat_activity</c>.</summary>
    public const string ListenerApplicationName = "fily-event-bus";

    // NOTIFY refuses payloads of 8000 bytes or more.
    private const int NotifyPayloadLimit = 7999;

    private static readonly TimeSpan _keepAliveInterval = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan _minRetryDelay = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan _maxRetryDelay = TimeSpan.FromSeconds(30);

    private readonly NpgsqlDataSource _publishDataSource;
    private readonly NpgsqlDataSource _listenDataSource;
    private readonly ILogger<PostgreSqlEventBus> _logger;

    // Events and connected signals (null) in arrival order; one dispatcher runs the handlers.
    // shortcut: unbounded, so a stuck handler grows it; bound it if handlers ever do slow work inline.
    private readonly Channel<EventMessage?> _queue = Channel.CreateUnbounded<EventMessage?>(new UnboundedChannelOptions { SingleReader = true });
    private readonly CancellationTokenSource _stopping = new();
    private readonly Lock _subscriptionsLock = new();
    private EventSubscription[] _subscriptions = [];
    private readonly Task _listenTask;
    private readonly Task _dispatchTask;

    /// <summary>Creates the bus and starts listening.</summary>
    /// <param name="publishDataSource">The plug-in's pooled data source, used to publish.</param>
    /// <param name="connectionString">The connection string; the listening connection is opened from it without pooling.</param>
    /// <param name="logger">The logger.</param>
    public PostgreSqlEventBus(NpgsqlDataSource publishDataSource, string connectionString, ILogger<PostgreSqlEventBus> logger)
    {
        _publishDataSource = publishDataSource;
        _logger = logger;
        _listenDataSource = NpgsqlDataSource.Create(new NpgsqlConnectionStringBuilder(connectionString)
        {
            Pooling = false,
            ApplicationName = ListenerApplicationName,
            TcpKeepAlive = true,
            TcpKeepAliveTime = 5,
            TcpKeepAliveInterval = 1,
        });

        // The loops run as long as the plug-in: they must not carry the caller's async locals (such
        // as a request's HttpContext), which would keep that caller's plug-in in memory.
        using (ExecutionContext.SuppressFlow())
        {
            _listenTask = Task.Run(() => ListenAsync(_stopping.Token), CancellationToken.None);
            _dispatchTask = Task.Run(() => DispatchAsync(_stopping.Token), CancellationToken.None);
        }
    }

    /// <inheritdoc />
    public async Task PublishAsync(string topic, string payload, CancellationToken cancellationToken)
    {
        EventBusRules.ThrowIfInvalidTopic(topic);
        EventBusRules.ThrowIfInvalidPayload(payload);
        var text = EventEnvelope.Write(topic, payload);
        if (Encoding.UTF8.GetByteCount(text) > NotifyPayloadLimit)
        {
            throw new ArgumentException($"The event on '{topic}' takes more than the {NotifyPayloadLimit} bytes that PostgreSQL's NOTIFY carries.", nameof(payload));
        }

        // A connection of its own, outside any transaction of the caller: the event goes out now.
        await using var npgsqlCommand = _publishDataSource.CreateCommand("select pg_notify($1, $2)");
        npgsqlCommand.Parameters.Add(new NpgsqlParameter { Value = ChannelName });
        npgsqlCommand.Parameters.Add(new NpgsqlParameter { Value = text });
        await npgsqlCommand.ExecuteNonQueryAsync(cancellationToken);
    }

    /// <inheritdoc />
    public IDisposable Subscribe(string topic, Func<EventMessage, CancellationToken, Task> handler)
    {
        EventBusRules.ThrowIfInvalidTopic(topic);
        ArgumentNullException.ThrowIfNull(handler);
        return Add(new EventSubscription(this, topic, (eventMessage, cancellationToken) =>
        {
            return handler(eventMessage!, cancellationToken);
        }));
    }

    /// <inheritdoc />
    public IDisposable SubscribeConnected(Func<CancellationToken, Task> handler)
    {
        ArgumentNullException.ThrowIfNull(handler);
        return Add(new EventSubscription(this, null, (_, cancellationToken) =>
        {
            return handler(cancellationToken);
        }));
    }

    /// <summary>Ends a subscription.</summary>
    /// <param name="eventSubscription">The subscription.</param>
    public void Remove(EventSubscription eventSubscription)
    {
        lock (_subscriptionsLock)
        {
            _subscriptions = [.. _subscriptions.Where(s => s != eventSubscription)];
        }
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        await _stopping.CancelAsync();
        _queue.Writer.TryComplete();
        await Task.WhenAll(_listenTask, _dispatchTask);
        lock (_subscriptionsLock)
        {
            _subscriptions = [];
        }

        await _listenDataSource.DisposeAsync();
        _stopping.Dispose();
    }

    private EventSubscription Add(EventSubscription eventSubscription)
    {
        lock (_subscriptionsLock)
        {
            _subscriptions = [.. _subscriptions, eventSubscription];
        }

        return eventSubscription;
    }

    private async Task ListenAsync(CancellationToken stopping)
    {
        var retryDelay = _minRetryDelay;
        while (true)
        {
            try
            {
                await using var npgsqlConnection = await _listenDataSource.OpenConnectionAsync(stopping);
                npgsqlConnection.Notification += OnNotification;
                await ExecuteAsync(npgsqlConnection, $"listen {ChannelName}", stopping);
                retryDelay = _minRetryDelay;
                EventBusLog.Connected(_logger);
                _queue.Writer.TryWrite(null);
                while (true)
                {
                    if (!await npgsqlConnection.WaitAsync(_keepAliveInterval, stopping))
                    {
                        await ExecuteAsync(npgsqlConnection, "select 1", stopping);
                    }
                }
            }
            catch (OperationCanceledException) when (stopping.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                EventBusLog.Disconnected(_logger, retryDelay, ex);
            }

            try
            {
                await Task.Delay(retryDelay, stopping);
            }
            catch (OperationCanceledException)
            {
                return;
            }

            retryDelay = TimeSpan.FromTicks(Math.Min(retryDelay.Ticks * 2, _maxRetryDelay.Ticks));
        }
    }

    private void OnNotification(object sender, NpgsqlNotificationEventArgs e)
    {
        if (e.Channel != ChannelName)
        {
            return;
        }

        if (EventEnvelope.Read(e.Payload) is { } eventMessage)
        {
            _queue.Writer.TryWrite(eventMessage);
        }
        else
        {
            EventBusLog.MalformedNotification(_logger);
        }
    }

    private async Task DispatchAsync(CancellationToken stopping)
    {
        try
        {
            await foreach (var eventMessage in _queue.Reader.ReadAllAsync(stopping))
            {
                foreach (var eventSubscription in Volatile.Read(ref _subscriptions))
                {
                    if (eventSubscription.Topic == eventMessage?.Topic)
                    {
                        await InvokeAsync(eventSubscription, eventMessage, stopping);
                    }
                }
            }
        }
        catch (OperationCanceledException) when (stopping.IsCancellationRequested)
        {
            // Stopping.
        }
    }

    private async Task InvokeAsync(EventSubscription eventSubscription, EventMessage? eventMessage, CancellationToken stopping)
    {
        try
        {
            await eventSubscription.InvokeAsync(eventMessage, stopping);
        }
        catch (Exception ex)
        {
            if (!stopping.IsCancellationRequested)
            {
                EventBusLog.HandlerFailed(_logger, eventSubscription.Topic, ex);
            }
        }
    }

    private static async Task ExecuteAsync(NpgsqlConnection npgsqlConnection, string sql, CancellationToken cancellationToken)
    {
        await using var npgsqlCommand = new NpgsqlCommand(sql, npgsqlConnection);
        await npgsqlCommand.ExecuteNonQueryAsync(cancellationToken);
    }
}
