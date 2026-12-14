namespace EByte.Fily.Host.DataProtection;

/// <summary>
/// The key encryption keys Fily knows: the current one, which encrypts new Data Protection keys, and
/// previous ones, which only decrypt keys stored before a rotation. They are bootstrap settings,
/// read once at start from environment variables or a mounted file, never from the database.
/// </summary>
internal sealed class KeyEncryptionKeyRing
{
    /// <summary>The configuration section of the settings.</summary>
    public const string SectionName = "Fily:DataProtection";

    private readonly Dictionary<string, KeyEncryptionKey> _keys;

    private KeyEncryptionKeyRing(KeyEncryptionKey current, IEnumerable<KeyEncryptionKey> previous, string? generatedFile)
    {
        Current = current;
        GeneratedFile = generatedFile;
        _keys = previous.Append(current).DistinctBy(k => k.Id).ToDictionary(k => k.Id);
    }

    /// <summary>Gets the key that encrypts new Data Protection keys.</summary>
    public KeyEncryptionKey Current { get; }

    /// <summary>Gets the file a new key was written to at this start, if Fily created one.</summary>
    public string? GeneratedFile { get; }

    /// <summary>Finds a key by its id.</summary>
    /// <param name="id">The key's id.</param>
    /// <returns>The key, or <see langword="null"/> if Fily does not have it.</returns>
    public KeyEncryptionKey? Find(string id)
    {
        return _keys.GetValueOrDefault(id);
    }

    /// <summary>
    /// Reads the keys from <c>Fily:DataProtection</c>: <c>KeyEncryptionKey</c> (Base64) or
    /// <c>KeyEncryptionKeyFile</c> (a file holding it), <c>PreviousKeyEncryptionKeys</c>
    /// (comma-separated) and <c>GenerateKeyEncryptionKey</c> (create the file if it is missing).
    /// </summary>
    /// <param name="configuration">The configuration.</param>
    /// <returns>The keys.</returns>
    /// <exception cref="InvalidOperationException">No key is set, or a setting is invalid.</exception>
    public static KeyEncryptionKeyRing Load(IConfiguration configuration)
    {
        var section = configuration.GetSection(SectionName);
        var keyText = section["KeyEncryptionKey"];
        var keyFile = section["KeyEncryptionKeyFile"];
        if (!string.IsNullOrWhiteSpace(keyText) && !string.IsNullOrWhiteSpace(keyFile))
        {
            throw new InvalidOperationException($"Set either {SectionName}:KeyEncryptionKey or {SectionName}:KeyEncryptionKeyFile, not both.");
        }

        KeyEncryptionKey current;
        string? generatedFile = null;
        if (!string.IsNullOrWhiteSpace(keyText))
        {
            current = KeyEncryptionKey.Parse(keyText, $"{SectionName}:KeyEncryptionKey");
        }
        else if (!string.IsNullOrWhiteSpace(keyFile))
        {
            var generate = section.GetValue<bool>("GenerateKeyEncryptionKey");
            if (!File.Exists(keyFile) && generate && TryCreateKeyFile(keyFile))
            {
                generatedFile = Path.GetFullPath(keyFile);
            }

            if (!File.Exists(keyFile))
            {
                throw new InvalidOperationException(
                    $"The key encryption key file {Path.GetFullPath(keyFile)} ({SectionName}:KeyEncryptionKeyFile) does not exist. "
                    + $"A single container may create it with {SectionName}:GenerateKeyEncryptionKey=true.");
            }

            current = KeyEncryptionKey.Parse(File.ReadAllText(keyFile), $"The key encryption key file {Path.GetFullPath(keyFile)}");
        }
        else
        {
            throw new InvalidOperationException(
                "Fily encrypts its Data Protection keys (which protect sessions and stored secrets) with a key encryption key that is not "
                + $"kept in the database, and none is set. Set {SectionName}:KeyEncryptionKey (environment variable "
                + "Fily__DataProtection__KeyEncryptionKey) to 32 random bytes in Base64, such as the output of 'openssl rand -base64 32', "
                + $"or {SectionName}:KeyEncryptionKeyFile to a file that holds it. A single container may create the file itself in its "
                + $"data volume with {SectionName}:GenerateKeyEncryptionKey=true and {SectionName}:KeyEncryptionKeyFile=/data/keys/kek. "
                + "Every pod of a deployment needs the same key.");
        }

        var previous = (section["PreviousKeyEncryptionKeys"] ?? "")
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(text => KeyEncryptionKey.Parse(text, $"An entry of {SectionName}:PreviousKeyEncryptionKeys"));
        return new KeyEncryptionKeyRing(current, previous.ToList(), generatedFile);
    }

    private static bool TryCreateKeyFile(string keyFile)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(keyFile))!);
        var fileStreamOptions = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write };
        if (!OperatingSystem.IsWindows())
        {
            fileStreamOptions.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
        }

        try
        {
            using var streamWriter = new StreamWriter(keyFile, fileStreamOptions);
            streamWriter.Write(KeyEncryptionKey.Generate());
            return true;
        }
        catch (IOException) when (File.Exists(keyFile))
        {
            // Another process on the same volume created it first; use theirs.
            return false;
        }
    }
}
