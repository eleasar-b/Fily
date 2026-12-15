namespace EByte.Fily.Contracts.Settings;

/// <summary>Why values cannot be saved, and which settings it is about.</summary>
/// <param name="Keys">The configuration keys of the settings the problem is about; empty when it is about none in particular.</param>
/// <param name="Message">What is wrong, in a sentence for the settings page.</param>
public sealed record SettingProblem(IReadOnlyList<string> Keys, string Message);
