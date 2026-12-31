namespace EByte.Fily.Host.Tests;

/// <summary>Who has access to a node, as <c>/api/ebyte.fily.files/{id}/access</c> returns it.</summary>
/// <param name="NodeId">The node's id.</param>
/// <param name="Owner">The owner.</param>
/// <param name="Entries">The grants.</param>
internal sealed record AccessListResponse(Guid NodeId, AccessEntryResponse Owner, AccessEntryResponse[] Entries);
