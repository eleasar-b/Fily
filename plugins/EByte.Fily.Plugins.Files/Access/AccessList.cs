namespace EByte.Fily.Plugins.Files.Access;

/// <summary>Who has access to a node.</summary>
/// <param name="NodeId">The node's id.</param>
/// <param name="Owner">The owner, who always has manage access.</param>
/// <param name="Entries">The people and groups with a grant on the node or a folder above it, by name.</param>
public sealed record AccessList(Guid NodeId, AccessEntry Owner, IReadOnlyList<AccessEntry> Entries);
