namespace EByte.Fily.Host.Tests;

/// <summary>A search result as the API returns it.</summary>
/// <param name="Id">The node's id.</param>
/// <param name="Kind">Folder or File.</param>
/// <param name="Name">The node's name.</param>
/// <param name="Location">The readable folders above it.</param>
/// <param name="Shared">Whether it is in someone else's space.</param>
/// <param name="Access">The caller's access.</param>
internal sealed record SearchItemDto(Guid Id, string Kind, string Name, string Location, bool Shared, string Access);
