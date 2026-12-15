using EByte.Fily.Contracts.Previews;
using EByte.Fily.Plugins.Thumbnails;
using EByte.Fily.Plugins.Thumbnails.Audio;
using EByte.Fily.Plugins.Thumbnails.OpenDocument;
using EByte.Fily.Plugins.Thumbnails.Pdf;
using EByte.Fily.Plugins.Thumbnails.Text;
using EByte.Splicer;
using Microsoft.Extensions.DependencyInjection;

[assembly: SplicerPlugin("8c2e5a17-4b3d-4f90-a6e1-9d7b0c3f2a58", "EByte.Fily.Thumbnails", DisplayName = "Thumbnails")]

namespace EByte.Fily.Plugins.Thumbnails;

/// <summary>Makes thumbnails of images, SVG drawings, PDF, text, audio and OpenDocument files, for the files plug-in to keep and show.</summary>
public sealed class ThumbnailsPlugin : IPlugin
{
    /// <inheritdoc />
    public void ConfigureServices(IServiceCollection services)
    {
        services.AddSingleton<IThumbnailGenerator, ImageThumbnailGenerator>();
        services.AddSingleton<IThumbnailGenerator, PdfThumbnailGenerator>();
        services.AddSingleton<IThumbnailGenerator, TextThumbnailGenerator>();
        services.AddSingleton<IThumbnailGenerator, AudioCoverThumbnailGenerator>();
        services.AddSingleton<IThumbnailGenerator, OpenDocumentThumbnailGenerator>();
    }
}
