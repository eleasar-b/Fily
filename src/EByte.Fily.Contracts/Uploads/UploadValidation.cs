namespace EByte.Fily.Contracts.Uploads;

/// <summary>What an <see cref="IUploadHandler"/> says about a new upload that it accepts.</summary>
/// <param name="OwnerId">The account whose quota the upload counts against.</param>
/// <param name="ReplacedBytes">
/// The size of the content the upload replaces when it finishes; the quota check credits it, so replacing
/// a file needs room only for the growth.
/// </param>
public sealed record UploadValidation(Guid OwnerId, long ReplacedBytes = 0);
