namespace EByte.Fily.Host.Users;

/// <summary>A person or group that access can be given to.</summary>
/// <param name="Kind">"User" or "Group".</param>
/// <param name="Id">The account id (as text) or the group name.</param>
/// <param name="Name">The name to show.</param>
/// <param name="Email">The person's email address, if known; <see langword="null"/> for groups.</param>
internal sealed record DirectoryEntry(string Kind, string Id, string Name, string? Email);
