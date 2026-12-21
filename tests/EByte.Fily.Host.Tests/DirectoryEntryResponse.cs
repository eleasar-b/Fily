namespace EByte.Fily.Host.Tests;

/// <summary>A person or group as <c>/api/directory</c> returns it.</summary>
/// <param name="Kind">User or Group.</param>
/// <param name="Id">The account id or group name.</param>
/// <param name="Name">The name.</param>
/// <param name="Email">The email address.</param>
internal sealed record DirectoryEntryResponse(string Kind, string Id, string Name, string? Email);
