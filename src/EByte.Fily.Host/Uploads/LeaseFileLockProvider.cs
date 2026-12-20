using EByte.Fily.Contracts.Coordination;
using tusdotnet.Interfaces;

namespace EByte.Fily.Host.Uploads;

/// <summary>Gives tus a lock per upload that holds across all pods.</summary>
internal sealed class LeaseFileLockProvider : ITusFileLockProvider
{
    private readonly ILeaseProvider _leaseProvider;

    /// <summary>Creates the provider.</summary>
    /// <param name="leaseProvider">The lease provider.</param>
    public LeaseFileLockProvider(ILeaseProvider leaseProvider)
    {
        _leaseProvider = leaseProvider;
    }

    /// <inheritdoc />
    public Task<ITusFileLock> AquireLock(string fileId)
    {
        return Task.FromResult<ITusFileLock>(new LeaseFileLock(_leaseProvider, fileId));
    }
}
