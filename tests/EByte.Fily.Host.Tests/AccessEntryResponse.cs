namespace EByte.Fily.Host.Tests;

/// <summary>A person or group with access, as <c>/api/ebyte.fily.files/{id}/access</c> returns it.</summary>
/// <param name="PrincipalKind">User or Group.</param>
/// <param name="PrincipalId">The account id or group name.</param>
/// <param name="Name">The name to show.</param>
/// <param name="AccessLevel">The access.</param>
/// <param name="InheritedFromId">The folder the grant is on, if not on the node itself.</param>
internal sealed record AccessEntryResponse(string PrincipalKind, string PrincipalId, string Name, string AccessLevel, Guid? InheritedFromId);
