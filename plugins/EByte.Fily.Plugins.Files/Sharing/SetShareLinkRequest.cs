using System.Text.Json.Serialization;

namespace EByte.Fily.Plugins.Files.Sharing;

/// <summary>The settings of a share link to create or change.</summary>
/// <param name="Expires">When the link stops working; <see langword="null"/> for never. Must be in the future.</param>
/// <param name="PasswordRequired">Whether visitors must enter a password.</param>
/// <param name="Password">
/// The new password; <see langword="null"/> keeps the link's current one. Needed when the link gets a
/// password for the first time.
/// </param>
public sealed record SetShareLinkRequest(DateTimeOffset? Expires, [property: JsonRequired] bool PasswordRequired, string? Password);
