namespace EByte.Fily.Contracts.Metadata;

/// <summary>The thumbnail made for a blob's content; files that share a blob share its thumbnail.</summary>
/// <param name="BlobId">The id of the blob the thumbnail shows.</param>
/// <param name="ThumbnailBlobId">The id of the blob that holds the thumbnail, or null when no generator could make one.</param>
/// <param name="ContentType">The thumbnail's image type, or null when there is none.</param>
/// <param name="Generators">The names of the generators that could make it when it was made, best first, separated by commas.</param>
public sealed record BlobThumbnail(string BlobId, string? ThumbnailBlobId, string? ContentType, string Generators);
