using EByte.Fily.Contracts;
using EByte.Fily.Contracts.Storage;
using EByte.Fily.Plugins.S3Blobs;
using EByte.Splicer;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

[assembly: SplicerPlugin("9e4b7a1c-3d2f-4f8e-b6a5-1c7d0e9f2a48", "EByte.Fily.BlobStore.S3", DisplayName = "S3 storage")]
[assembly: FilyPlugin(Stage = PluginStage.Infrastructure)]

namespace EByte.Fily.Plugins.S3Blobs;

/// <summary>
/// Stores blobs in a bucket of Amazon S3 or an S3-compatible server (MinIO, Ceph, SeaweedFS, Garage),
/// so the pods need no shared volume.
/// </summary>
public sealed class S3BlobsPlugin : IPlugin
{
    /// <inheritdoc />
    public void ConfigureServices(IServiceCollection services)
    {
        services.AddSingleton<IBlobStore>(serviceProvider =>
        {
            var (settings, amazonS3Client) = S3BlobsSettings.Read(serviceProvider.GetRequiredService<IConfiguration>());
            return new S3BlobStore(amazonS3Client, settings);
        });
    }
}
