using System.Security.Cryptography;

namespace EByte.Fily.Host.DataProtection;

/// <summary>
/// A 256-bit key that encrypts the Data Protection keys before they are stored (the key encryption
/// key, KEK). It never goes into the database; its id, stored next to each encrypted key, tells
/// which KEK decrypts it.
/// </summary>
internal sealed class KeyEncryptionKey
{
    /// <summary>The size of a key encryption key in bytes.</summary>
    public const int SizeInBytes = 32;

    private KeyEncryptionKey(string id, byte[] key)
    {
        Id = id;
        Key = key;
    }

    /// <summary>Gets the key's id: the first 8 bytes of its SHA-256 hash, as hex.</summary>
    public string Id { get; }

    /// <summary>Gets the key's bytes.</summary>
    public byte[] Key { get; }

    /// <summary>Reads a key from its Base64 text.</summary>
    /// <param name="text">32 bytes in Base64, such as the output of <c>openssl rand -base64 32</c>.</param>
    /// <param name="source">Where the text came from, for the error message.</param>
    /// <returns>The key.</returns>
    /// <exception cref="InvalidOperationException">The text is not 32 bytes in Base64.</exception>
    public static KeyEncryptionKey Parse(string text, string source)
    {
        byte[] key;
        try
        {
            key = Convert.FromBase64String(text.Trim());
        }
        catch (FormatException)
        {
            key = [];
        }

        if (key.Length != SizeInBytes)
        {
            throw new InvalidOperationException(
                $"{source} must be {SizeInBytes} random bytes in Base64, such as the output of 'openssl rand -base64 32'.");
        }

        return new KeyEncryptionKey(Convert.ToHexStringLower(SHA256.HashData(key).AsSpan(0, 8)), key);
    }

    /// <summary>Creates a new random key.</summary>
    /// <returns>The key's Base64 text.</returns>
    public static string Generate()
    {
        return Convert.ToBase64String(RandomNumberGenerator.GetBytes(SizeInBytes));
    }
}
