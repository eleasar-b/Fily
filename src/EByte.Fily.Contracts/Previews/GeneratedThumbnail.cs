namespace EByte.Fily.Contracts.Previews;

/// <summary>A thumbnail that an <see cref="IThumbnailGenerator"/> made.</summary>
/// <param name="Content">The image's bytes.</param>
/// <param name="ContentType">The image's type: <c>image/webp</c>, <c>image/png</c> or <c>image/jpeg</c>; others are discarded.</param>
public sealed record GeneratedThumbnail(byte[] Content, string ContentType);
