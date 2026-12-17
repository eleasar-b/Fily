using EByte.Fily.TestPlugins.Relay.Contracts;

namespace EByte.Fily.TestPlugins.Relay;

/// <summary>Passes text on unchanged.</summary>
internal sealed class RelayService : IRelay
{
    /// <inheritdoc />
    public string Pass(string text)
    {
        return text;
    }
}
