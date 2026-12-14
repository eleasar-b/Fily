using EByte.Fily.Contracts.Metadata;

namespace EByte.Fily.Plugins.Files.Access;

/// <summary>The body of a request that gives a person or group access to a node.</summary>
/// <param name="PrincipalKind">Whether <paramref name="PrincipalId"/> is a person or a group.</param>
/// <param name="PrincipalId">The person's account id or the group's name.</param>
/// <param name="AccessLevel">The access to give.</param>
public sealed record SetGrantRequest(PrincipalKind PrincipalKind, string PrincipalId, AccessLevel AccessLevel);
