using EByte.Fily.Contracts.Roles;

namespace EByte.Fily.TestPlugins.Relay.Contracts;

/// <summary>A role that a plug-in defines itself, for tests.</summary>
[FilyRole("Test.Relay", "Relay", RoleCardinality.ExactlyOne, Description = "Passes text on, for tests.")]
public interface IRelay
{
    /// <summary>Returns the text unchanged.</summary>
    /// <param name="text">The text.</param>
    /// <returns><paramref name="text"/>.</returns>
    string Pass(string text);
}
