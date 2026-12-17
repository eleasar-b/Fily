namespace EByte.Fily.Host.Plugins;

/// <summary>The technical details of a plug-in, read from its folder.</summary>
/// <param name="Location">The plug-in's folder.</param>
/// <param name="MainAssembly">The file name of the plug-in's main assembly.</param>
/// <param name="TargetFramework">The .NET version it was built for, such as <c>.NET 11</c>, if it says.</param>
/// <param name="ContractsProvided">The contract assemblies it shares with other plug-ins, as name and version.</param>
/// <param name="ContractsUsed">Fily's contracts and other plug-ins' contracts it uses, as name and version.</param>
internal sealed record AdminPluginTechnical(
    string Location,
    string? MainAssembly,
    string? TargetFramework,
    IReadOnlyList<AdminContract> ContractsProvided,
    IReadOnlyList<AdminContract> ContractsUsed);
