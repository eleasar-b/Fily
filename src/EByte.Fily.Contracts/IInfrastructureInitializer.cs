namespace EByte.Fily.Contracts;

/// <summary>
/// Work an infrastructure plug-in does once all infrastructure plug-ins are loaded and
/// <see cref="IFilyStores"/> is bound, before the feature plug-ins load, such as loading the saved
/// settings so feature plug-ins see them while they register their services. Register it in the
/// plug-in's services; the host runs every one and does not start until they are done.
/// </summary>
public interface IInfrastructureInitializer
{
    /// <summary>Does the work.</summary>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>A task that completes when the work is done; a failure stops Fily from starting.</returns>
    Task InitializeAsync(CancellationToken cancellationToken);
}
