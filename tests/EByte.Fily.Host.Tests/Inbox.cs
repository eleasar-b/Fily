using System.Threading.Channels;
using EByte.Fily.Contracts.Messaging;

namespace EByte.Fily.Host.Tests;

/// <summary>Collects the payloads of one topic, for tests.</summary>
internal sealed class Inbox : IDisposable
{
    private readonly Channel<string> _payloads = Channel.CreateUnbounded<string>();
    private readonly IDisposable _subscription;

    /// <summary>Subscribes to a topic.</summary>
    /// <param name="eventBus">The bus.</param>
    /// <param name="topic">The topic.</param>
    public Inbox(IEventBus eventBus, string topic)
    {
        _subscription = eventBus.Subscribe(topic, (eventMessage, _) =>
        {
            _payloads.Writer.TryWrite(eventMessage.Payload);
            return Task.CompletedTask;
        });
    }

    /// <summary>Waits for payloads.</summary>
    /// <param name="count">How many.</param>
    /// <returns>The payloads, in arrival order.</returns>
    public async Task<string[]> TakeAsync(int count)
    {
        using var cancellationTokenSource = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        var payloads = new string[count];
        for (var index = 0; index < count; index++)
        {
            payloads[index] = await _payloads.Reader.ReadAsync(cancellationTokenSource.Token);
        }

        return payloads;
    }

    /// <summary>Waits until a payload is there, and takes it.</summary>
    /// <param name="timeout">How long to wait.</param>
    /// <returns>Whether one came.</returns>
    public async Task<bool> WaitAsync(TimeSpan timeout)
    {
        using var cancellationTokenSource = new CancellationTokenSource(timeout);
        try
        {
            await _payloads.Reader.ReadAsync(cancellationTokenSource.Token);
            return true;
        }
        catch (OperationCanceledException)
        {
            return false;
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _subscription.Dispose();
    }
}
