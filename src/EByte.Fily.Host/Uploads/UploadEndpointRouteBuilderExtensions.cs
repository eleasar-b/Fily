using EByte.Fily.Contracts.Identity;
using EByte.Fily.Contracts.Messaging;
using EByte.Fily.Contracts.Metadata;
using EByte.Fily.Contracts.Storage;
using EByte.Fily.Host.Roles;
using EByte.Fily.Host.Users;
using tusdotnet;
using tusdotnet.Models;
using tusdotnet.Models.Configuration;

namespace EByte.Fily.Host.Uploads;

/// <summary>Maps the tus endpoint for resumable uploads.</summary>
internal static class UploadEndpointRouteBuilderExtensions
{
    /// <summary>The path of the tus endpoint.</summary>
    public const string UploadPath = "/api/uploads";

    /// <summary>Maps the tus endpoint at <see cref="UploadPath"/>.</summary>
    /// <param name="endpoints">The endpoint builder.</param>
    /// <returns>The mapped endpoint.</returns>
    public static IEndpointConventionBuilder MapUploads(this IEndpointRouteBuilder endpoints)
    {
        return endpoints.MapTus(UploadPath, CreateConfigurationAsync);
    }

    // tus asks once per request: the store works for the person who sends it.
    private static Task<DefaultTusConfiguration> CreateConfigurationAsync(HttpContext httpContext)
    {
        var serviceProvider = httpContext.RequestServices;
        var filyTusStore = new FilyTusStore(
            serviceProvider.GetRequiredService<IMetadataStore>(),
            serviceProvider.GetRequiredService<IUserStore>(),
            serviceProvider.GetRequiredService<IBlobStore>(),
            serviceProvider.GetRequiredService<FeatureRoleLookup>(),
            serviceProvider.GetRequiredService<TimeProvider>(),
            serviceProvider.GetRequiredService<QuotaPolicy>(),
            serviceProvider.GetRequiredService<IClientEvents>(),
            httpContext.GetUserAccount());
        return Task.FromResult(new DefaultTusConfiguration
        {
            Store = filyTusStore,
            FileLockProvider = serviceProvider.GetRequiredService<LeaseFileLockProvider>(),
            Events = new Events
            {
                OnFileCompleteAsync = async fileCompleteContext =>
                {
                    // Not the request's token: a client that leaves after its last byte must not cut the completion short.
                    await filyTusStore.CompleteAsync(fileCompleteContext.FileId, CancellationToken.None);
                },
            },
        });
    }
}
