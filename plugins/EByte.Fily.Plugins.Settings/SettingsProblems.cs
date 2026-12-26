using EByte.Fily.Contracts.Problems;

namespace EByte.Fily.Plugins.Settings;

/// <summary>The expected errors of the settings plug-in; the general ones are <see cref="FilyProblems"/>.</summary>
internal static class SettingsProblems
{
    /// <summary>The section has no setting with that key.</summary>
    public static readonly ProblemType UnknownSetting = new ProblemType("settings.unknown-setting", 400, "{key} is not a setting of this section.");

    /// <summary>The setting never comes from the settings page.</summary>
    public static readonly ProblemType DeploymentOnly = new ProblemType("settings.deployment-only", 400, "{title} can only be set by the deployment, with {variable}.");

    /// <summary>The deployment sets the value, which wins over the settings page.</summary>
    public static readonly ProblemType Locked = new ProblemType("settings.locked", 400, "{title} is set by {source}.");
}
