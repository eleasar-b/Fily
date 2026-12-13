using EByte.Fily.Host.Files;

namespace EByte.Fily.Host.Api;

/// <summary>Maps the HTTP API for folders and files.</summary>
internal static class FileApiEndpointRouteBuilderExtensions
{
    /// <summary>Maps the folder and file endpoints below <c>/api</c>.</summary>
    /// <param name="endpoints">The endpoint builder.</param>
    /// <returns>The group of the mapped endpoints.</returns>
    public static RouteGroupBuilder MapFileApi(this IEndpointRouteBuilder endpoints)
    {
        var routeGroupBuilder = endpoints.MapGroup("/api");

        routeGroupBuilder.MapGet("/folders/root", async (FileService fileService, CancellationToken cancellationToken) =>
        {
            return await fileService.GetRootAsync(cancellationToken);
        });

        routeGroupBuilder.MapGet("/folders/{folderId:guid}", async (Guid folderId, FileService fileService, CancellationToken cancellationToken) =>
        {
            return await fileService.GetFolderAsync(folderId, cancellationToken);
        });

        routeGroupBuilder.MapGet("/folders/{folderId:guid}/children", async (Guid folderId, FileService fileService, CancellationToken cancellationToken) =>
        {
            return await fileService.GetChildrenAsync(folderId, cancellationToken);
        });

        routeGroupBuilder.MapPost("/folders/{folderId:guid}/children", async (Guid folderId, CreateFolderRequest createFolderRequest, FileService fileService, CancellationToken cancellationToken) =>
        {
            var folder = await fileService.CreateFolderAsync(folderId, createFolderRequest.Name, cancellationToken);
            return Results.Created($"/api/folders/{folder.Id}", folder);
        });

        routeGroupBuilder.MapGet("/files/{fileId:guid}/content", async (Guid fileId, FileService fileService, CancellationToken cancellationToken) =>
        {
            var (file, content) = await fileService.OpenFileAsync(fileId, cancellationToken);
            return Results.Stream(content, "application/octet-stream", file.Name, file.Modified, enableRangeProcessing: content.CanSeek);
        });

        return routeGroupBuilder;
    }
}
