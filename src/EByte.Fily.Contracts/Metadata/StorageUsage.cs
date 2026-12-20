namespace EByte.Fily.Contracts.Metadata;

/// <summary>The storage one account uses, as its quota counts it.</summary>
/// <param name="FilesBytes">Files outside the trash.</param>
/// <param name="TrashBytes">Files in the trash, also those inside a trashed folder.</param>
/// <param name="UploadBytes">Unfinished uploads that are still going, at their full announced length.</param>
public sealed record StorageUsage(long FilesBytes, long TrashBytes, long UploadBytes)
{
    /// <summary>Gets the total that the quota limits.</summary>
    public long TotalBytes => FilesBytes + TrashBytes + UploadBytes;
}
