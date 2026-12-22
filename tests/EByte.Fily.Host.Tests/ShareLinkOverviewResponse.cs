namespace EByte.Fily.Host.Tests;

/// <summary>One of the caller's share links as the Share links page gets it.</summary>
/// <param name="NodeId">The shared node's id.</param>
/// <param name="Name">The shared node's name.</param>
/// <param name="FolderId">The folder that holds the node, if the caller may open it.</param>
/// <param name="Location">The readable folders above the node.</param>
/// <param name="Path">The link's path, /s/{token}.</param>
internal sealed record ShareLinkOverviewResponse(Guid NodeId, string Name, Guid? FolderId, string Location, string Path);
