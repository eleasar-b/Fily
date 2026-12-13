namespace EByte.Fily.Host.Hosting;

/// <summary>A plug-in frontend the shell loads.</summary>
/// <param name="Key">The plug-in's key.</param>
/// <param name="DisplayName">The plug-in's name for people.</param>
/// <param name="Entry">The URL of the plug-in's entry module.</param>
internal sealed record ShellApp(string Key, string DisplayName, string Entry);
