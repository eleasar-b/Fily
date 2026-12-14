namespace EByte.Fily.Host.Storage;

/// <summary>The configuration keys of the trash.</summary>
internal static class StorageSettings
{
    /// <summary>How many days folders and files stay in the trash before they are removed for good; default <see cref="DefaultTrashRetentionDays"/>.</summary>
    public const string TrashRetentionDays = "Fily:Trash:RetentionDays";

    /// <summary>The days in the trash if none are configured.</summary>
    public const int DefaultTrashRetentionDays = 30;
}
