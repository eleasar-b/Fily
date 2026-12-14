namespace EByte.Fily.Contracts.Metadata;

/// <summary>
/// Gives a person or a group access to a folder or file and everything in it. For each person or
/// group the grant closest to a node wins; someone in several groups gets the highest level.
/// </summary>
/// <param name="NodeId">The folder or file.</param>
/// <param name="PrincipalKind">Whether <paramref name="PrincipalId"/> is a person or a group.</param>
/// <param name="PrincipalId">The person's account id (as text) or the group's name.</param>
/// <param name="AccessLevel">The access given; never <see cref="AccessLevel.None"/>.</param>
public sealed record Grant(Guid NodeId, PrincipalKind PrincipalKind, string PrincipalId, AccessLevel AccessLevel);
