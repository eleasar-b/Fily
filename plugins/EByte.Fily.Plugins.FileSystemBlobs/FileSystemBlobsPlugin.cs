using EByte.Fily.Contracts;
using EByte.Fily.Contracts.Storage;
using EByte.Fily.Plugins.FileSystemBlobs;
using EByte.Splicer;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

[assembly: SplicerPlugin("5d0f3c2a-7b1e-4c9d-8a6f-2e4b9c1d7f30", "EByte.Fily.BlobStore.FileSystem", DisplayName = "File system storage")]
[assembly: FilyPlugin(Stage = PluginStage.Infrastructure)]

namespace EByte.Fily.Plugins.FileSystemBlobs;

/// <summary>
/// Stores blobs as files below one folder. For development, or in Kubernetes on a volume that
/// all pods mount read-write (ReadWriteMany).
/// </summary>
public sealed class FileSystemBlobsPlugin : IPlugin
{
    /// <inheritdoc />
    public void ConfigureServices(IServiceCollection services)
    {
        services.AddSingleton<IBlobStore>(serviceProvider =>
        {
            var rootPath = serviceProvider.GetRequiredService<IConfiguration>().GetSection(FileSystemBlobsOptions.Section).Get<FileSystemBlobsOptions>()?.RootPath;
            if (string.IsNullOrWhiteSpace(rootPath))
            {
                throw new InvalidOperationException($"Set {FileSystemBlobsOptions.Section}:RootPath to the folder that holds the blobs.");
            }

            return new FileSystemBlobStore(Path.GetFullPath(rootPath));
        });
    }
}
