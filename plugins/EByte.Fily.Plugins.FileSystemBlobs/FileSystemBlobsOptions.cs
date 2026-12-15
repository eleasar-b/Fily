using EByte.Fily.Contracts.Settings;

namespace EByte.Fily.Plugins.FileSystemBlobs;

/// <summary>The plug-in's settings, below <c>Fily:FileSystemBlobs</c>; only the deployment sets them.</summary>
[Settings(Section, Title = "File system blob storage")]
public sealed class FileSystemBlobsOptions
{
    /// <summary>The configuration section of the plug-in.</summary>
    public const string Section = "Fily:FileSystemBlobs";

    /// <summary>Gets or sets the folder that holds the blobs.</summary>
    [Setting("Folder", Description = "The folder that holds the files; every instance must mount it read-write.")]
    [Bootstrap]
    public string RootPath { get; set; } = "";
}
