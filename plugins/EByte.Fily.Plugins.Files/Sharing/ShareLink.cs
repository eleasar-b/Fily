namespace EByte.Fily.Plugins.Files.Sharing;

/// <summary>
/// A public link to a folder or file: anyone who has it may view and download the node and, for a
/// folder, everything in it. A node has at most one link.
/// </summary>
/// <param name="NodeId">The shared folder or file.</param>
/// <param name="Token">The secret part of the link's URL.</param>
/// <param name="CreatedBy">The account that created the link; the link works only while that account may share the node.</param>
/// <param name="Created">When the link was created.</param>
/// <param name="Expires">When the link stops working; <see langword="null"/> for never.</param>
/// <param name="PasswordHash">The hash of the password visitors must enter; <see langword="null"/> for none.</param>
public sealed record ShareLink(Guid NodeId, string Token, Guid CreatedBy, DateTimeOffset Created, DateTimeOffset? Expires, string? PasswordHash);
