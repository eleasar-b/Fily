using System.Security.Cryptography;
using System.Text;
using System.Xml.Linq;
using Microsoft.AspNetCore.DataProtection.XmlEncryption;

namespace EByte.Fily.Host.DataProtection;

/// <summary>
/// Decrypts a Data Protection key that <see cref="AesGcmXmlEncryptor"/> encrypted, with whichever of
/// the configured key encryption keys it names. The key manager finds this class by the type name
/// stored with every key, so its name and namespace must never change.
/// </summary>
internal sealed class AesGcmXmlDecryptor : IXmlDecryptor
{
    /// <summary>The element that holds an encrypted key.</summary>
    public static readonly XName ElementName = XName.Get("encryptedKey", "urn:fily:data-protection");

    /// <summary>The attribute with the id of the key encryption key.</summary>
    public const string KeyEncryptionKeyAttribute = "kek";

    /// <summary>The size of the AES-GCM nonce in bytes.</summary>
    public const int NonceSize = 12;

    /// <summary>The size of the AES-GCM tag in bytes.</summary>
    public const int TagSize = 16;

    private readonly KeyEncryptionKeyRing _keyEncryptionKeyRing;

    /// <summary>Creates the decryptor; the key manager calls this constructor.</summary>
    /// <param name="serviceProvider">The host's services, which hold the key encryption keys.</param>
    public AesGcmXmlDecryptor(IServiceProvider serviceProvider)
    {
        _keyEncryptionKeyRing = serviceProvider.GetRequiredService<KeyEncryptionKeyRing>();
    }

    /// <inheritdoc />
    public XElement Decrypt(XElement encryptedElement)
    {
        var keyEncryptionKeyId = (string?)encryptedElement.Attribute(KeyEncryptionKeyAttribute)
            ?? throw new CryptographicException("An encrypted Data Protection key does not name its key encryption key.");
        var keyEncryptionKey = _keyEncryptionKeyRing.Find(keyEncryptionKeyId)
            ?? throw new CryptographicException(
                $"A Data Protection key is encrypted with the key encryption key {keyEncryptionKeyId}, which is not configured. "
                + "Set it as Fily:DataProtection:KeyEncryptionKey or in Fily:DataProtection:PreviousKeyEncryptionKeys.");

        var payload = Convert.FromBase64String(encryptedElement.Value);
        var nonce = payload.AsSpan(0, NonceSize);
        var tag = payload.AsSpan(payload.Length - TagSize);
        var ciphertext = payload.AsSpan(NonceSize, payload.Length - NonceSize - TagSize);
        var plaintext = new byte[ciphertext.Length];
        try
        {
            using var aesGcm = new AesGcm(keyEncryptionKey.Key, TagSize);
            aesGcm.Decrypt(nonce, ciphertext, tag, plaintext, Encoding.UTF8.GetBytes(keyEncryptionKeyId));
            return XElement.Parse(Encoding.UTF8.GetString(plaintext));
        }
        finally
        {
            CryptographicOperations.ZeroMemory(plaintext);
        }
    }
}
