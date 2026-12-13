using EByte.Fily.Host.Hosting;
using tusdotnet.Interfaces;

namespace EByte.Fily.Host.Uploads;

/// <summary>Gives tus a lock per upload that holds across all pods.</summary>
internal sealed class LeaseFileLockProvider : ITusFileLockProvider
{
    private readonly FilyStores _filyStores;

    /// <summary>Creates the provider.</summary>
    /// <param name="filyStores">The stores, for the lease provider.</param>
    public LeaseFileLockProvider(FilyStores filyStores)
    {
        _filyStores = filyStores;
    }

    /// <inheritdoc />
    public Task<ITusFileLock> AquireLock(string fileId)
    {
        return Task.FromResult<ITusFileLock>(new LeaseFileLock(_filyStores.Leases, fileId));
    }
}
