namespace EByte.Fily.Host.Tests;

/// <summary>A folder or file in the trash as the API returns it.</summary>
/// <param name="Id">The node's id.</param>
/// <param name="Kind">Folder or File.</param>
/// <param name="Name">The node's name.</param>
/// <param name="Location">The folders it was deleted from.</param>
/// <param name="OwnerId">The owner's account id.</param>
/// <param name="ItemCount">How many folders and files a folder holds.</param>
internal sealed record TrashItemResponse(Guid Id, string Kind, string Name, string Location, Guid OwnerId, int? ItemCount = null);
