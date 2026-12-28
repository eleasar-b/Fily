using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Threading.Channels;
using EByte.Fily.Contracts.Messaging;
using EByte.Fily.Host.Storage;

namespace EByte.Fily.Host.Messaging;

/// <summary>
/// Carries events to browser tabs: an event goes over the event bus to every pod, and each pod passes
/// it to the tabs connected to it (<see cref="ClientEventsController"/>).
/// </summary>
internal sealed class ClientEvents : BackgroundService, IClientEvents
{
    /// <summary>The event bus topic that carries the events between pods.</summary>
    public const string Topic = "client-events.raised";

    /// <summary>The event a tab gets when it connects, and when events may have been lost: it loads its state.</summary>
    public const string ConnectedEvent = "connected";

    // At most 39 bytes per id, so with the longest name the payload stays below EventBusRules.MaxPayloadBytes.
    private const int MaxUserIdsPerEvent = 100;
    private const int MaxWaitingEvents = 64;
    private const string PingEvent = "ping";

    // Proxies cut connections that stay quiet, often after 30 or 60 seconds.
    private static readonly TimeSpan _pingInterval = TimeSpan.FromSeconds(15);

    private readonly IEventBus _eventBus;
    private readonly StorageWarning _storageWarning;
    private readonly ILogger<ClientEvents> _logger;
    private readonly ConcurrentDictionary<Channel<string>, Guid> _connections = new();
    private IDisposable? _eventSubscription;
    private IDisposable? _connectedSubscription;

    /// <summary>Creates the service.</summary>
    /// <param name="eventBus">The event bus.</param>
    /// <param name="storageWarning">Warns people whose storage changed when it is almost full.</param>
    /// <param name="logger">Logs events that could not be sent.</param>
    public ClientEvents(IEventBus eventBus, StorageWarning storageWarning, ILogger<ClientEvents> logger)
    {
        _eventBus = eventBus;
        _storageWarning = storageWarning;
        _logger = logger;
    }

    /// <inheritdoc />
    public async Task RaiseAsync(IReadOnlyCollection<Guid> userIds, string eventName)
    {
        EventBusRules.ThrowIfInvalidTopic(eventName);
        try
        {
            foreach (var chunk in userIds.Chunk(MaxUserIdsPerEvent))
            {
                await _eventBus.PublishAsync(Topic, JsonSerializer.Serialize(new ClientEvent(eventName, chunk)), CancellationToken.None);
            }
        }
        catch (Exception ex)
        {
            ClientEventsLog.RaiseFailed(_logger, eventName, ex);
        }

        // Everything that changes storage raises this event, in the host and in plug-ins, on one pod.
        if (eventName == IClientEvents.StorageChanged)
        {
            await _storageWarning.CheckAsync(userIds);
        }
    }

    /// <summary>Connects a tab and returns its events, starting with <see cref="ConnectedEvent"/>, until the token is canceled.</summary>
    /// <param name="userId">The account the tab is signed in with.</param>
    /// <param name="cancellationToken">Ends the events; the sequence then completes without an exception.</param>
    /// <returns>The names of the events.</returns>
    public async IAsyncEnumerable<string> ReadAsync(Guid userId, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var channel = Channel.CreateBounded<string>(MaxWaitingEvents);
        _connections[channel] = userId;
        try
        {
            Send(channel, ConnectedEvent);
            await using var cancellationTokenRegistration = cancellationToken.Register(() => channel.Writer.TryComplete());
            await foreach (var eventName in channel.Reader.ReadAllAsync(CancellationToken.None))
            {
                yield return eventName;
            }
        }
        finally
        {
            _connections.TryRemove(channel, out _);
        }
    }

    /// <summary>Subscribes to the event bus before the server takes requests, so a connected tab misses no event.</summary>
    /// <param name="cancellationToken">Cancels the start.</param>
    /// <returns>A task that completes when the service has started.</returns>
    public override Task StartAsync(CancellationToken cancellationToken)
    {
        _eventSubscription = _eventBus.Subscribe(Topic, OnRaisedAsync);
        _connectedSubscription = _eventBus.SubscribeConnected(OnBusConnectedAsync);
        return base.StartAsync(cancellationToken);
    }

    /// <inheritdoc />
    public override void Dispose()
    {
        _eventSubscription?.Dispose();
        _connectedSubscription?.Dispose();
        base.Dispose();
    }

    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var periodicTimer = new PeriodicTimer(_pingInterval);
        while (await periodicTimer.WaitForNextTickAsync(stoppingToken))
        {
            SendToAll(PingEvent);
        }
    }

    private static void Send(Channel<string> channel, string eventName)
    {
        // A tab that does not keep up is cut off; it connects again and loads its state.
        if (!channel.Writer.TryWrite(eventName))
        {
            channel.Writer.TryComplete();
        }
    }

    private Task OnRaisedAsync(EventMessage eventMessage, CancellationToken cancellationToken)
    {
        var clientEvent = JsonSerializer.Deserialize<ClientEvent>(eventMessage.Payload)!;
        var userIds = clientEvent.UserIds.ToHashSet();
        foreach (var (channel, userId) in _connections)
        {
            if (userIds.Contains(userId))
            {
                Send(channel, clientEvent.Name);
            }
        }

        return Task.CompletedTask;
    }

    // While the bus was away, events of other pods were lost.
    private Task OnBusConnectedAsync(CancellationToken cancellationToken)
    {
        SendToAll(ConnectedEvent);
        return Task.CompletedTask;
    }

    private void SendToAll(string eventName)
    {
        foreach (var (channel, _) in _connections)
        {
            Send(channel, eventName);
        }
    }
}
