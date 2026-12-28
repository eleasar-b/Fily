using EByte.Fily.Contracts.Problems;

namespace EByte.Fily.TestPlugins.SettingsProbe;

/// <summary>The errors of the probe.</summary>
public static class SettingsProbeProblems
{
    /// <summary>The limit is reached.</summary>
    public static readonly ProblemType LimitReached = new ProblemType("settings-probe.limit-reached", 409, "{name} allows only {limit}.");
}
