using EByte.Splicer;

namespace EByte.Fily.Host.Plugins;

/// <summary>Works out which feature plug-ins cannot run because a plug-in they need is switched off.</summary>
internal static class PluginGraph
{
    /// <summary>
    /// Returns the plug-ins that must not run: the switched-off ones, and every plug-in that needs one
    /// of them, directly or through others, the way Splicer matches dependencies (by exported assembly).
    /// </summary>
    /// <param name="plugins">The installed feature plug-ins.</param>
    /// <param name="switchedOff">The ids of the plug-ins that are switched off.</param>
    /// <returns>
    /// By plug-in id, the switched-off plug-ins it waits for; empty for a plug-in that is switched off itself.
    /// </returns>
    public static Dictionary<Guid, HashSet<Guid>> Blocked(IReadOnlyList<PluginDescriptor> plugins, IEnumerable<Guid> switchedOff)
    {
        var blocked = switchedOff.ToDictionary(id => id, _ => new HashSet<Guid>());
        bool changed;
        do
        {
            changed = false;
            foreach (var pluginDescriptor in plugins.Where(p => !blocked.ContainsKey(p.Id)))
            {
                var reasons = new HashSet<Guid>();
                foreach (var dependency in plugins.Where(d => d.Id != pluginDescriptor.Id && blocked.ContainsKey(d.Id) && Needs(pluginDescriptor, d)))
                {
                    reasons.UnionWith(blocked[dependency.Id].Count == 0 ? [dependency.Id] : blocked[dependency.Id]);
                }

                if (reasons.Count > 0)
                {
                    blocked[pluginDescriptor.Id] = reasons;
                    changed = true;
                }
            }
        }
        while (changed);

        return blocked;
    }

    /// <summary>Returns whether a plug-in needs another one: it references one of the other's contract assemblies.</summary>
    /// <param name="pluginDescriptor">The plug-in.</param>
    /// <param name="dependency">The other plug-in.</param>
    /// <returns><see langword="true"/> if Splicer loads it only together with the other.</returns>
    public static bool Needs(PluginDescriptor pluginDescriptor, PluginDescriptor dependency)
    {
        return pluginDescriptor.References.Any(r => dependency.Exports.Any(e => string.Equals(e.Name, r.Name, StringComparison.OrdinalIgnoreCase)));
    }
}
