using EByte.Fily.Contracts.Coordination;
using tusdotnet.Interfaces;

namespace EByte.Fily.Host.Uploads;

/// <summary>
/// The lock on one upload, held as a deployment-wide lease so only one pod writes to it. If the
/// lease is lost during a write, tusdotnet stops reading the request and answers 409 Conflict; the
/// client then resumes on whichever pod holds the lease.
/// </summary>
internal sealed class LeaseFileLock : ITusLeasedFileLock
{
    private readonly ILeaseProvider _leaseProvider;
    private readonly string _leaseName;
    private ILease? _lease;

    /// <summary>Creates the lock; it is not taken yet.</summary>
    /// <param name="leaseProvider">Hands out the lease.</param>
    /// <param name="fileId">The tus file id of the upload.</param>
    public LeaseFileLock(ILeaseProvider leaseProvider, string fileId)
    {
        _leaseProvider = leaseProvider;
        _leaseName = "upload:" + fileId;
    }

    /// <inheritdoc />
    public CancellationToken LockLostToken => _lease?.Lost ?? CancellationToken.None;

    /// <inheritdoc />
    public async Task<bool> Lock()
    {
        _lease ??= await _leaseProvider.TryAcquireAsync(_leaseName, CancellationToken.None);
        return _lease is not null;
    }

    /// <inheritdoc />
    public async Task ReleaseIfHeld()
    {
        var lease = _lease;
        _lease = null;
        if (lease is not null)
        {
            // A lost lease frees nothing here: the provider releases only what this lease still holds.
            await lease.DisposeAsync();
        }
    }
}
