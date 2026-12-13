namespace EByte.Fily.Contracts.Coordination;

/// <summary>A lease of <see cref="ILeaseProvider"/>; disposing it ends the lease.</summary>
public interface ILease : IAsyncDisposable
{
    /// <summary>
    /// Gets a token that is canceled when the lease ends before it is disposed, for example because
    /// the connection that holds it broke. A holder must stop the work the lease protects, since
    /// another holder may take the lease soon after.
    /// </summary>
    CancellationToken Lost { get; }
}
