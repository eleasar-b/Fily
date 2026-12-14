namespace EByte.Fily.Plugins.Files.Sharing;

/// <summary>A visitor's password for a share link.</summary>
/// <param name="Password">The password.</param>
public sealed record UnlockRequest(string Password);
