using EByte.Fily.Contracts.Metadata;
using EByte.Fily.Contracts.Problems;
using EByte.Fily.Plugins.Files.Previews;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace EByte.Fily.Plugins.Files.Api;

/// <summary>The response for a file's thumbnail, for signed-in people and share links alike.</summary>
internal static class ThumbnailResults
{
    /// <summary>Returns a file's thumbnail, made first if it is missing.</summary>
    /// <param name="thumbnailService">The thumbnail service.</param>
    /// <param name="response">The response, which gets the headers.</param>
    /// <param name="file">The file.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The thumbnail.</returns>
    /// <exception cref="ProblemException">The file has no thumbnail.</exception>
    public static async Task<IActionResult> ThumbnailAsync(ThumbnailService thumbnailService, HttpResponse response, Node file, CancellationToken cancellationToken)
    {
        var thumbnail = await thumbnailService.OpenAsync(file, cancellationToken);
        if (thumbnail is null)
        {
            throw new ProblemException(FilesProblems.NoThumbnail);
        }

        response.Headers.XContentTypeOptions = "nosniff";
        // The UI adds the file's modified time to the URL, so new content gets a new URL.
        response.Headers.CacheControl = "private, max-age=86400";
        return new FileStreamResult(thumbnail.Value.Content, thumbnail.Value.ContentType);
    }
}
