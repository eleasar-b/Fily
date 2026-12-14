using System.Security.Cryptography;
using System.Text;
using System.Xml.Linq;
using Microsoft.AspNetCore.DataProtection.XmlEncryption;

namespace EByte.Fily.Host.DataProtection;

/// <summary>
/// Encrypts a new Data Protection key with AES-256-GCM under the current key encryption key before
/// the key manager stores it, so the database never holds key material in plain text.
/// </summary>
internal sealed class AesGcmXmlEncryptor : IXmlEncryptor
{
    private readonly KeyEncryptionKey _keyEncryptionKey;

    /// <summary>Creates the encryptor.</summary>
    /// <param name="keyEncryptionKey">The key encryption key to encrypt with.</param>
    public AesGcmXmlEncryptor(KeyEncryptionKey keyEncryptionKey)
    {
        _keyEncryptionKey = keyEncryptionKey;
    }

    /// <inheritdoc />
    public EncryptedXmlInfo Encrypt(XElement plaintextElement)
    {
        var plaintext = Encoding.UTF8.GetBytes(plaintextElement.ToString(SaveOptions.DisableFormatting));
        // nonce | ciphertext | tag; the key's id is authenticated, so a key cannot be moved under another id.
        var payload = new byte[AesGcmXmlDecryptor.NonceSize + plaintext.Length + AesGcmXmlDecryptor.TagSize];
        var nonce = payload.AsSpan(0, AesGcmXmlDecryptor.NonceSize);
        RandomNumberGenerator.Fill(nonce);
        try
        {
            using var aesGcm = new AesGcm(_keyEncryptionKey.Key, AesGcmXmlDecryptor.TagSize);
            aesGcm.Encrypt(
                nonce,
                plaintext,
                payload.AsSpan(AesGcmXmlDecryptor.NonceSize, plaintext.Length),
                payload.AsSpan(AesGcmXmlDecryptor.NonceSize + plaintext.Length),
                Encoding.UTF8.GetBytes(_keyEncryptionKey.Id));
        }
        finally
        {
            CryptographicOperations.ZeroMemory(plaintext);
        }

        var encryptedElement = new XElement(
            AesGcmXmlDecryptor.ElementName,
            new XAttribute(AesGcmXmlDecryptor.KeyEncryptionKeyAttribute, _keyEncryptionKey.Id),
            Convert.ToBase64String(payload));
        return new EncryptedXmlInfo(encryptedElement, typeof(AesGcmXmlDecryptor));
    }
}
