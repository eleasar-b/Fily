namespace EByte.Fily.Plugins.Files.Trash;

/// <summary>How long the trash keeps what is in it.</summary>
/// <param name="Days">Days a folder or file stays in the trash before it is removed for good.</param>
public sealed record TrashRetention(int Days);
