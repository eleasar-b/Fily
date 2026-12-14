namespace EByte.Fily.Plugins.Files.Api;

/// <summary>Where a folder or file moves and what it is called there.</summary>
/// <param name="ParentId">The target folder's id; <see langword="null"/> to keep the folder and only rename.</param>
/// <param name="Name">The new name; <see langword="null"/> to keep the name.</param>
public sealed record MoveRequest(Guid? ParentId, string? Name);
