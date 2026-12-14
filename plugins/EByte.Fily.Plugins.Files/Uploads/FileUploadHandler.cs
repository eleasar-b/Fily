using EByte.Fily.Contracts;
using EByte.Fily.Contracts.Identity;
using EByte.Fily.Contracts.Metadata;
using EByte.Fily.Contracts.Uploads;
using EByte.Fily.Plugins.Files.Access;

namespace EByte.Fily.Plugins.Files.Uploads;

/// <summary>
/// Turns finished uploads into files. Upload metadata: <c>filename</c> (required) and
/// <c>parentId</c> (the target folder; the uploader's home folder if it is missing). The uploader
/// needs write access to the folder; the file counts against the quota of the folder's owner.
/// </summary>
internal sealed class FileUploadHandler : IUploadHandler
{
    /// <summary>The metadata key of the file's name.</summary>
    public const string FileNameKey = "filename";

    /// <summary>The metadata key of the target folder's id.</summary>
    public const string ParentIdKey = "parentId";

    private readonly FileService _fileService;
    private readonly IFilyStores _filyStores;

    /// <summary>Creates the handler.</summary>
    /// <param name="fileService">Reads and changes the file tree.</param>
    /// <param name="filyStores">The stores.</param>
    public FileUploadHandler(FileService fileService, IFilyStores filyStores)
    {
        _fileService = fileService;
        _filyStores = filyStores;
    }

    /// <inheritdoc />
    public async Task<UploadValidation> ValidateAsync(IReadOnlyDictionary<string, string> metadata, UserAccount userAccount, CancellationToken cancellationToken)
    {
        var problem = NodeName.Validate(metadata.GetValueOrDefault(FileNameKey));
        if (problem is not null)
        {
            return UploadValidation.Refuse($"Metadata '{FileNameKey}': {problem}");
        }

        try
        {
            if (!metadata.TryGetValue(ParentIdKey, out var parentIdText))
            {
                return UploadValidation.Accept((await _fileService.GetHomeAsync(userAccount, cancellationToken)).OwnerId);
            }

            if (!Guid.TryParse(parentIdText, out var parentId))
            {
                return UploadValidation.Refuse($"Metadata '{ParentIdKey}' is not a folder id.");
            }

            var parentAccess = await _fileService.GetAccessAsync(parentId, NodeKind.Folder, userAccount, AccessLevel.Write, cancellationToken);
            return UploadValidation.Accept(parentAccess.Node.OwnerId);
        }
        catch (Exception ex) when (ex is NodeNotFoundException or AccessDeniedException)
        {
            return UploadValidation.Refuse(ex.Message);
        }
    }

    /// <inheritdoc />
    public async Task CompleteAsync(UploadSession uploadSession, IReadOnlyDictionary<string, string> metadata, string blobId, CancellationToken cancellationToken)
    {
        // The target was checked when the upload started; the session knows the owner.
        var parentId = metadata.TryGetValue(ParentIdKey, out var parentIdText)
            ? Guid.Parse(parentIdText)
            : (await _filyStores.Metadata.GetOrCreateHomeAsync(uploadSession.OwnerId, cancellationToken)).Id;
        await _fileService.AddUploadedFileAsync(uploadSession, parentId, metadata[FileNameKey], blobId, cancellationToken);
    }
}
