using System.Runtime.Loader;
using EByte.Fily.Contracts.Messaging;

namespace EByte.Fily.Host.Messaging;

/// <summary>
/// The event bus as plug-ins see it: it forwards to the bus plug-in, which it looks up on every call,
/// and ends a plug-in's subscriptions when that plug-in's load context starts to unload, so the bus
/// never keeps a handler of an unloaded plug-in.
/// </summary>
internal sealed class PluginEventBus : IEventBus
{
    private readonly Func<IEventBus> _resolveEventBus;

    /// <summary>Creates the bus.</summary>
    /// <param name="resolveEventBus">Finds the bus that the selected plug-in provides.</param>
    public PluginEventBus(Func<IEventBus> resolveEventBus)
    {
        _resolveEventBus = resolveEventBus;
    }

    /// <inheritdoc />
    public Task PublishAsync(string topic, string payload, CancellationToken cancellationToken)
    {
        return _resolveEventBus().PublishAsync(topic, payload, cancellationToken);
    }

    /// <inheritdoc />
    public IDisposable Subscribe(string topic, Func<EventMessage, CancellationToken, Task> handler)
    {
        ArgumentNullException.ThrowIfNull(handler);
        return EndOnUnload(handler, _resolveEventBus().Subscribe(topic, handler));
    }

    /// <inheritdoc />
    public IDisposable SubscribeConnected(Func<CancellationToken, Task> handler)
    {
        ArgumentNullException.ThrowIfNull(handler);
        return EndOnUnload(handler, _resolveEventBus().SubscribeConnected(handler));
    }

    private static IDisposable EndOnUnload(Delegate handler, IDisposable subscription)
    {
        // The handler's code, or the object it runs on, tells which plug-in it belongs to.
        var assemblyLoadContext = CollectibleLoadContext(handler.Method.Module.Assembly)
            ?? CollectibleLoadContext(handler.Target?.GetType().Assembly);
        return assemblyLoadContext is null ? subscription : new PluginSubscription(assemblyLoadContext, subscription);
    }

    private static AssemblyLoadContext? CollectibleLoadContext(System.Reflection.Assembly? assembly)
    {
        return assembly is not null && AssemblyLoadContext.GetLoadContext(assembly) is { IsCollectible: true } assemblyLoadContext
            ? assemblyLoadContext
            : null;
    }
}
