namespace EByte.Fily.Plugins.PostgreSql.Metadata;

/// <summary>A blob that no node used any more when it was recorded; the host's cleanup deletes it.</summary>
/// <param name="BlobId">The blob's id.</param>
/// <param name="Orphaned">When the last node that used it was removed.</param>
internal sealed record OrphanedBlob(string BlobId, DateTimeOffset Orphaned);
