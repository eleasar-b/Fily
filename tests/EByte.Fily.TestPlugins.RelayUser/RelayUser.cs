using EByte.Fily.TestPlugins.Relay.Contracts;

namespace EByte.Fily.TestPlugins.RelayUser;

/// <summary>Takes the relay in its constructor, so the role is a required need.</summary>
/// <param name="relay">The relay.</param>
internal sealed class RelayUser(IRelay relay)
{
    /// <summary>Gets the relay.</summary>
    public IRelay Relay => relay;
}
