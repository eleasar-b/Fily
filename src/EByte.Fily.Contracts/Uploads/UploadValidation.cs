namespace EByte.Fily.Contracts.Uploads;

/// <summary>The answer of an <see cref="IUploadHandler"/> to a new upload.</summary>
/// <param name="OwnerId">The account whose quota the upload counts against; empty if it is refused.</param>
/// <param name="Problem">Why the upload is refused; <see langword="null"/> if it is accepted.</param>
/// <param name="ReplacedBytes">
/// The size of the content the upload replaces when it finishes; the quota check credits it, so replacing
/// a file needs room only for the growth.
/// </param>
public sealed record UploadValidation(Guid OwnerId, string? Problem, long ReplacedBytes = 0)
{
    /// <summary>Accepts an upload.</summary>
    /// <param name="ownerId">The account whose quota the upload counts against.</param>
    /// <param name="replacedBytes">The size of the content the upload replaces, if any.</param>
    /// <returns>The acceptance.</returns>
    public static UploadValidation Accept(Guid ownerId, long replacedBytes = 0)
    {
        return new UploadValidation(ownerId, null, replacedBytes);
    }

    /// <summary>Refuses an upload.</summary>
    /// <param name="problem">Why, in words for the person who uploads.</param>
    /// <returns>The refusal.</returns>
    public static UploadValidation Refuse(string problem)
    {
        return new UploadValidation(Guid.Empty, problem);
    }
}
