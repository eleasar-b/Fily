using EByte.Fily.Contracts.Uploads;

namespace EByte.Fily.Plugins.Files.Uploads;

/// <summary>
/// Turns finished uploads into files. Upload metadata: <c>filename</c> (required) and
/// <c>parentId</c> (the target folder; the root folder if it is missing).
/// </summary>
internal sealed class FileUploadHandler : IUploadHandler
{
    /// <summary>The metadata key of the file's name.</summary>
    public const string FileNameKey = "filename";

    /// <summary>The metadata key of the target folder's id.</summary>
    public const string ParentIdKey = "parentId";

    private readonly FileService _fileService;

    /// <summary>Creates the handler.</summary>
    /// <param name="fileService">Reads and changes the file tree.</param>
    public FileUploadHandler(FileService fileService)
    {
        _fileService = fileService;
    }

    /// <inheritdoc />
    public async Task<string?> ValidateAsync(IReadOnlyDictionary<string, string> metadata, CancellationToken cancellationToken)
    {
        var problem = NodeName.Validate(metadata.GetValueOrDefault(FileNameKey));
        if (problem is not null)
        {
            return $"Metadata '{FileNameKey}': {problem}";
        }

        try
        {
            await GetParentIdAsync(metadata, cancellationToken);
            return null;
        }
        catch (NodeNotFoundException ex)
        {
            return ex.Message;
        }
    }

    /// <inheritdoc />
    public async Task CompleteAsync(UploadSession uploadSession, IReadOnlyDictionary<string, string> metadata, string blobId, CancellationToken cancellationToken)
    {
        var parentId = await GetParentIdAsync(metadata, cancellationToken);
        await _fileService.AddUploadedFileAsync(uploadSession, parentId, metadata[FileNameKey], blobId, cancellationToken);
    }

    private async Task<Guid> GetParentIdAsync(IReadOnlyDictionary<string, string> metadata, CancellationToken cancellationToken)
    {
        if (!metadata.TryGetValue(ParentIdKey, out var parentIdText))
        {
            return (await _fileService.GetRootAsync(cancellationToken)).Id;
        }

        if (!Guid.TryParse(parentIdText, out var parentId))
        {
            throw new NodeNotFoundException($"Metadata '{ParentIdKey}' is not a folder id.");
        }

        return (await _fileService.GetFolderAsync(parentId, cancellationToken)).Id;
    }
}
