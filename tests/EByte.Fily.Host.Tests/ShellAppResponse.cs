namespace EByte.Fily.Host.Tests;

/// <summary>An app as <c>/api/shell/apps</c> returns it.</summary>
/// <param name="Key">The plug-in key.</param>
/// <param name="DisplayName">The plug-in's display name.</param>
/// <param name="Entry">The URL of the frontend module.</param>
internal sealed record ShellAppResponse(string Key, string DisplayName, string Entry);
