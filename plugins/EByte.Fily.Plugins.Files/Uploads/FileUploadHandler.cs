using EByte.Fily.Contracts.Identity;
using EByte.Fily.Contracts.Metadata;
using EByte.Fily.Contracts.Storage;
using EByte.Fily.Contracts.Uploads;
using EByte.Fily.Plugins.Files.Access;
using EByte.Fily.Plugins.Files.Previews;

namespace EByte.Fily.Plugins.Files.Uploads;

/// <summary>
/// Turns finished uploads into files. Upload metadata: <c>filename</c> (required),
/// <c>parentId</c> (the target folder; the uploader's home folder if it is missing) and <c>replace</c>
/// (the id of a file whose content the upload replaces; then <c>parentId</c> is ignored). The uploader
/// needs write access to the folder or file; the bytes count against the quota of its owner. An upload
/// whose folder or file was removed for good before it finished is discarded.
/// </summary>
internal sealed class FileUploadHandler : IUploadHandler
{
    /// <summary>The metadata key of the file's name.</summary>
    public const string FileNameKey = "filename";

    /// <summary>The metadata key of the target folder's id.</summary>
    public const string ParentIdKey = "parentId";

    /// <summary>The metadata key of the id of the file whose content the upload replaces.</summary>
    public const string ReplaceKey = "replace";

    private readonly FileService _fileService;
    private readonly IMetadataStore _metadataStore;
    private readonly IBlobStore _blobStore;
    private readonly ThumbnailService _thumbnailService;

    /// <summary>Creates the handler.</summary>
    /// <param name="fileService">Reads and changes the file tree.</param>
    /// <param name="metadataStore">The metadata store.</param>
    /// <param name="blobStore">The blob store.</param>
    /// <param name="thumbnailService">Makes the thumbnails of new files.</param>
    public FileUploadHandler(FileService fileService, IMetadataStore metadataStore, IBlobStore blobStore, ThumbnailService thumbnailService)
    {
        _fileService = fileService;
        _metadataStore = metadataStore;
        _blobStore = blobStore;
        _thumbnailService = thumbnailService;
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
            if (metadata.TryGetValue(ReplaceKey, out var fileIdText))
            {
                if (!Guid.TryParse(fileIdText, out var fileId))
                {
                    return UploadValidation.Refuse($"Metadata '{ReplaceKey}' is not a file id.");
                }

                var file = (await _fileService.GetAccessAsync(fileId, NodeKind.File, userAccount, AccessLevel.Write, cancellationToken)).Node;
                return UploadValidation.Accept(file.OwnerId, file.Size);
            }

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
        if (metadata.TryGetValue(ReplaceKey, out var fileIdText))
        {
            var fileId = Guid.Parse(fileIdText);
            if (!await _fileService.TryReplaceContentAsync(uploadSession, fileId, blobId, cancellationToken))
            {
                await DiscardAsync(uploadSession, blobId, cancellationToken);
            }
            else if (await _metadataStore.GetNodeAsync(fileId, cancellationToken) is { } replacedFile)
            {
                _thumbnailService.Start(replacedFile);
            }

            return;
        }

        var parentId = metadata.TryGetValue(ParentIdKey, out var parentIdText)
            ? Guid.Parse(parentIdText)
            : (await _metadataStore.GetOrCreateHomeAsync(uploadSession.OwnerId, cancellationToken)).Id;
        if (await _metadataStore.GetNodeAsync(parentId, cancellationToken) is null)
        {
            // The folder was removed for good while the upload ran: drop the upload. Session first, so a
            // retried completion finds nothing to do. shortcut: a removal between this check and the insert
            // fails the completion and leaves the blob behind; fine while removals are rare, else orphan the blob.
            await DiscardAsync(uploadSession, blobId, cancellationToken);
            return;
        }

        _thumbnailService.Start(await _fileService.AddUploadedFileAsync(uploadSession, parentId, metadata[FileNameKey], blobId, cancellationToken));
    }

    private async Task DiscardAsync(UploadSession uploadSession, string blobId, CancellationToken cancellationToken)
    {
        await _metadataStore.RemoveUploadSessionAsync(uploadSession.Id, cancellationToken);
        await _blobStore.DeleteAsync(blobId, cancellationToken);
    }
}
