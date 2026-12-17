using EByte.Fily.Contracts.Roles;

namespace EByte.Fily.Contracts.Coordination;

/// <summary>
/// Hands out named leases that at most one holder in the whole deployment has at a time, such as
/// the lock on an upload while one pod writes to it. A lease ends when its holder disposes it or
/// dies, so a crashed pod never blocks the others for good. A holder that loses its lease early
/// learns it through <see cref="ILease.Lost"/>.
/// </summary>
[FilyRole("Fily.MetadataStore", "Metadata store", RoleCardinality.ExactlyOne)]
public interface ILeaseProvider
{
    /// <summary>Tries to take a lease without waiting.</summary>
    /// <param name="name">The lease's name, such as <c>upload:3f2a…</c>.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The lease, to dispose when done; <see langword="null"/> if another holder has it.</returns>
    Task<ILease?> TryAcquireAsync(string name, CancellationToken cancellationToken);
}
