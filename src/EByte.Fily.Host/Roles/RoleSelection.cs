using EByte.Fily.Contracts.Roles;
using EByte.Splicer;

namespace EByte.Fily.Host.Roles;

/// <summary>
/// Which plug-in fills each role that exactly one plug-in fills: the one its setting
/// (<see cref="RoleDefinition.SettingKey"/>) names, or the only candidate. A plug-in whose every such
/// role went to another plug-in stays switched off.
/// </summary>
internal sealed class RoleSelection
{
    private readonly Dictionary<string, string> _selected = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> _inactive = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<string> _problems = [];

    private RoleSelection()
    {
    }

    /// <summary>Gets what is wrong with the choices: roles without a choice among several plug-ins, or settings that name an unsuitable plug-in.</summary>
    public IReadOnlyList<string> Problems => _problems;

    /// <summary>Works out the choices.</summary>
    /// <param name="roleCatalog">The roles.</param>
    /// <param name="plugins">The installed plug-ins, without contract packages.</param>
    /// <param name="isSwitchedOffByDeployment">Whether the deployment switches a plug-in off; such a plug-in is no candidate.</param>
    /// <param name="configuration">The configuration with the role settings.</param>
    /// <returns>The choices.</returns>
    public static RoleSelection Build(RoleCatalog roleCatalog, IReadOnlyList<PluginDescriptor> plugins, Func<string, bool> isSwitchedOffByDeployment, IConfiguration configuration)
    {
        var roleSelection = new RoleSelection();
        foreach (var roleDefinition in roleCatalog.Roles.Where(r => r.Cardinality == RoleCardinality.ExactlyOne))
        {
            var candidates = plugins.Where(p => !isSwitchedOffByDeployment(p.Key) && roleCatalog.Provides(p, roleDefinition.Key)).Select(p => p.Key).ToList();
            var setting = configuration[roleDefinition.SettingKey];
            if (!string.IsNullOrWhiteSpace(setting))
            {
                if (candidates.FirstOrDefault(c => string.Equals(c, setting.Trim(), StringComparison.OrdinalIgnoreCase)) is { } selected)
                {
                    roleSelection._selected[roleDefinition.Key] = selected;
                }
                else
                {
                    roleSelection._problems.Add($"{roleDefinition.EnvironmentVariable} names {setting.Trim()}, which is no installed plug-in that provides the {roleDefinition.Name} ({roleDefinition.Key}){CandidateList(candidates)}.");
                }
            }
            else if (candidates.Count == 1)
            {
                roleSelection._selected[roleDefinition.Key] = candidates[0];
            }
            else if (candidates.Count > 1)
            {
                roleSelection._problems.Add($"The plug-ins {string.Join(", ", candidates)} all provide the {roleDefinition.Name} ({roleDefinition.Key}); set {roleDefinition.EnvironmentVariable} to the one to use.");
            }
        }

        foreach (var pluginDescriptor in plugins)
        {
            var exactlyOneRoles = roleCatalog.ProvidesOf(pluginDescriptor).Select(roleCatalog.Find).OfType<RoleDefinition>().Where(r => r.Cardinality == RoleCardinality.ExactlyOne).ToList();
            if (exactlyOneRoles.Count > 0
                && exactlyOneRoles.All(r => roleSelection._selected.TryGetValue(r.Key, out var selected) && !string.Equals(selected, pluginDescriptor.Key, StringComparison.OrdinalIgnoreCase)))
            {
                roleSelection._inactive[pluginDescriptor.Key] = "Not active: " + string.Join(" ", exactlyOneRoles.Select(r =>
                    $"{r.Name} takes exactly one plug-in, and the deployment chose {NameOf(plugins, roleSelection._selected[r.Key])} ({r.EnvironmentVariable})."));
            }
        }

        return roleSelection;
    }

    /// <summary>Returns the plug-in chosen for a role that exactly one plug-in fills.</summary>
    /// <param name="roleKey">The role's key.</param>
    /// <returns>The plug-in's key, or <see langword="null"/> if none is installed or there is no choice among several.</returns>
    public string? Selected(string roleKey)
    {
        return _selected.GetValueOrDefault(roleKey);
    }

    /// <summary>Returns why a plug-in stays switched off because other plug-ins fill its roles.</summary>
    /// <param name="pluginKey">The plug-in's key.</param>
    /// <returns>The reason, naming the setting; <see langword="null"/> if the plug-in may run.</returns>
    public string? InactiveReason(string pluginKey)
    {
        return _inactive.GetValueOrDefault(pluginKey);
    }

    private static string NameOf(IReadOnlyList<PluginDescriptor> plugins, string pluginKey)
    {
        return plugins.FirstOrDefault(p => string.Equals(p.Key, pluginKey, StringComparison.OrdinalIgnoreCase))?.DisplayName ?? pluginKey;
    }

    private static string CandidateList(List<string> candidates)
    {
        return candidates.Count == 0 ? "" : "; installed: " + string.Join(", ", candidates);
    }
}
