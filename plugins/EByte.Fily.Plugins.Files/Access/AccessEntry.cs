using EByte.Fily.Contracts.Metadata;

namespace EByte.Fily.Plugins.Files.Access;

/// <summary>A person or group with access to a node, as the manage-access dialog shows it.</summary>
/// <param name="PrincipalKind">Whether it is a person or a group.</param>
/// <param name="PrincipalId">The person's account id (as text) or the group's name.</param>
/// <param name="Name">The name to show.</param>
/// <param name="Email">The person's email address, if known.</param>
/// <param name="AccessLevel">The access the grant gives.</param>
/// <param name="InheritedFromId">The folder above whose grant this is; <see langword="null"/> for a grant on the node itself.</param>
/// <param name="InheritedFromName">That folder's name.</param>
public sealed record AccessEntry(
    PrincipalKind PrincipalKind,
    string PrincipalId,
    string Name,
    string? Email,
    AccessLevel AccessLevel,
    Guid? InheritedFromId,
    string? InheritedFromName);
