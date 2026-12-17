using EByte.Fily.Contracts.Data;

namespace EByte.Fily.Plugins.Settings.Storage;

/// <summary>The plug-in's data: one item that holds every saved value; its version counts the saves.</summary>
internal static class SettingsData
{
    /// <summary>The key of the one item.</summary>
    public const string CurrentKey = "current";

    /// <summary>The collection of the saved values.</summary>
    public static readonly DataCollection<SavedSettings> Settings = new("settings", _ => CurrentKey);
}
