using System.Runtime.Loader;

namespace EByte.Fily.Host.Messaging;

/// <summary>
/// A plug-in's subscription to the event bus that ends by itself when the plug-in's load context
/// starts to unload. Only the plug-in holds it, and through its load context's
/// <see cref="AssemblyLoadContext.Unloading"/> event; the host keeps no reference.
/// </summary>
internal sealed class PluginSubscription : IDisposable
{
    private readonly AssemblyLoadContext _assemblyLoadContext;
    private IDisposable? _subscription;

    /// <summary>Creates the subscription.</summary>
    /// <param name="assemblyLoadContext">The plug-in's load context.</param>
    /// <param name="subscription">The bus's subscription, to end on unload.</param>
    public PluginSubscription(AssemblyLoadContext assemblyLoadContext, IDisposable subscription)
    {
        _assemblyLoadContext = assemblyLoadContext;
        _subscription = subscription;
        _assemblyLoadContext.Unloading += OnUnloading;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _assemblyLoadContext.Unloading -= OnUnloading;
        End();
    }

    private void OnUnloading(AssemblyLoadContext assemblyLoadContext)
    {
        End();
    }

    private void End()
    {
        Interlocked.Exchange(ref _subscription, null)?.Dispose();
    }
}
