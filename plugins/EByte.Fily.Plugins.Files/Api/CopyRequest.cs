using System.Text.Json.Serialization;

namespace EByte.Fily.Plugins.Files.Api;

/// <summary>Where a copy of a folder or file goes.</summary>
/// <param name="ParentId">The target folder's id.</param>
public sealed record CopyRequest([property: JsonRequired] Guid ParentId);
