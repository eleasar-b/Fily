namespace EByte.Fily.Host.Tests;

/// <summary>An item the plug-in data tests store.</summary>
/// <param name="Id">The key.</param>
/// <param name="OwnerId">Indexed, unique per test where the collection says so.</param>
/// <param name="Title">Indexed text.</param>
/// <param name="Size">An indexed number.</param>
/// <param name="Pinned">An indexed flag.</param>
/// <param name="Due">An indexed point in time, or none.</param>
internal sealed record TestNote(string Id, Guid OwnerId, string Title, int Size, bool Pinned, DateTimeOffset? Due);
