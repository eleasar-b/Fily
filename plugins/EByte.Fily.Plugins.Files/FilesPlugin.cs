using EByte.Fily.Contracts.Search;
using EByte.Fily.Contracts.Uploads;
using EByte.Fily.Plugins.Files;
using EByte.Fily.Plugins.Files.Access;
using EByte.Fily.Plugins.Files.Downloads;
using EByte.Fily.Plugins.Files.Operations;
using EByte.Fily.Plugins.Files.Previews;
using EByte.Fily.Plugins.Files.Recent;
using EByte.Fily.Plugins.Files.Search;
using EByte.Fily.Plugins.Files.Sharing;
using EByte.Fily.Plugins.Files.Trash;
using EByte.Fily.Plugins.Files.Uploads;
using EByte.Splicer;
using EByte.Splicer.AspNetCore;
using Microsoft.Extensions.DependencyInjection;

[assembly: SplicerPlugin("3e9a7c51-0d2b-4f86-b4e1-6a8c2d5f9b03", "EByte.Fily.Files", DisplayName = "Files")]
[assembly: SplicerWebPlugin(FrontendEntry = "index.js")]

namespace EByte.Fily.Plugins.Files;

/// <summary>The file tree: folders, files, the trash, share links, their HTTP API below <c>/api/ebyte.fily.files</c>, and the files that uploads become.</summary>
public sealed class FilesPlugin : IPlugin
{
    /// <inheritdoc />
    public void ConfigureServices(IServiceCollection services)
    {
        services.AddSingleton<ShareLinkStore>();
        services.AddSingleton<FileService>();
        services.AddSingleton<AccessService>();
        services.AddSingleton<NodeOperationService>();
        services.AddSingleton<TrashService>();
        services.AddSingleton<ISearchProvider, FileSearchProvider>();
        services.AddSingleton<ShareLinkService>();
        services.AddSingleton<RecentFileService>();
        services.AddSingleton<PublicShareService>();
        services.AddSingleton<ZipDownloadService>();
        services.AddSingleton<ThumbnailService>();
        services.AddSingleton<IUploadHandler, FileUploadHandler>();
    }
}
