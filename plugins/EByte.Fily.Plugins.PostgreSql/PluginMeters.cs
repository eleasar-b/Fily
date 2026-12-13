using System.Diagnostics.Metrics;
using System.Reflection;
using System.Runtime.Loader;

namespace EByte.Fily.Plugins.PostgreSql;

/// <summary>
/// Disposes the meters that libraries of this plug-in created and never dispose (EF Core does
/// that). A meter stays in the runtime's global list until it is disposed, and its observable
/// instruments point back into the plug-in, so the plug-in could not be unloaded.
/// </summary>
internal static class PluginMeters
{
    /// <summary>Disposes every meter with an observable instrument whose callback lives in this plug-in's load context.</summary>
    public static void DisposeAll()
    {
        var assemblyLoadContext = AssemblyLoadContext.GetLoadContext(typeof(PluginMeters).Assembly);
        if (assemblyLoadContext is null || assemblyLoadContext == AssemblyLoadContext.Default)
        {
            return;
        }

        var meters = new HashSet<Meter>();
        using (var meterListener = new MeterListener())
        {
            // Start reports every instrument that exists already.
            meterListener.InstrumentPublished = (instrument, _) =>
            {
                if (CallbackLoadContext(instrument) == assemblyLoadContext)
                {
                    meters.Add(instrument.Meter);
                }
            };
            meterListener.Start();
        }

        foreach (var meter in meters)
        {
            meter.Dispose();
        }
    }

    private static AssemblyLoadContext? CallbackLoadContext(Instrument instrument)
    {
        // shortcut: reads the instrument's private callback field; if a runtime renames it, the meter is
        // not found and the unload test fails. Replace with a Splicer feature once it tracks meters itself.
        for (var type = instrument.GetType(); type is not null; type = type.BaseType)
        {
            foreach (var field in type.GetFields(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
            {
                if (field.GetValue(instrument) is Delegate callback)
                {
                    return AssemblyLoadContext.GetLoadContext(callback.Method.Module.Assembly);
                }
            }
        }

        return null;
    }
}
