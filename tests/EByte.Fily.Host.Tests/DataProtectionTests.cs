using System.Security.Claims;
using EByte.Fily.Contracts.Identity;
using EByte.Fily.Host.DataProtection;
using EByte.Fily.Host.Tests.Fakes;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Xunit;

namespace EByte.Fily.Host.Tests;

/// <summary>Tests of the Data Protection keys' encryption at rest with the key encryption key (KEK).</summary>
public sealed class DataProtectionTests
{
    private const string Purpose = "test";
    private static readonly string _otherKeyEncryptionKey = KeyEncryptionKey.Generate();

    /// <summary>The stored keys hold no key material in plain text, only AES-GCM output under the KEK.</summary>
    [Fact]
    public async Task StoresKeysEncrypted()
    {
        await using var filyTestServer = Server(new InMemoryXmlRepository());

        Protect(filyTestServer, "secret");

        var element = Assert.Single(filyTestServer.XmlRepository.GetAllElements());
        Assert.DoesNotContain(element.Descendants(), e => e.Name.LocalName == "masterKey");
        var encryptedKey = Assert.Single(element.Descendants(AesGcmXmlDecryptor.ElementName));
        Assert.Equal(KeyEncryptionKeyId(FilyTestServer.KeyEncryptionKey), (string?)encryptedKey.Attribute(AesGcmXmlDecryptor.KeyEncryptionKeyAttribute));
    }

    /// <summary>Two hosts with the same KEK and key store accept each other's session cookies.</summary>
    [Fact]
    public async Task HostsWithTheSameKeyShareSessions()
    {
        var xmlRepository = new InMemoryXmlRepository();
        await using var firstPod = Server(xmlRepository);
        await using var secondPod = Server(xmlRepository);
        var authenticationTicket = new AuthenticationTicket(
            new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", "alice")], "test")), IdentityDefaults.SessionScheme);

        var cookie = SessionFormat(firstPod).Protect(authenticationTicket);
        var unprotected = SessionFormat(secondPod).Unprotect(cookie);

        Assert.Equal("alice", unprotected?.Principal.FindFirst("sub")?.Value);
    }

    /// <summary>Without a KEK the host does not start, rather than store keys unencrypted.</summary>
    [Fact]
    public async Task DoesNotStartWithoutAKey()
    {
        await using var filyTestServer = Server(new InMemoryXmlRepository(), ("Fily:DataProtection:KeyEncryptionKey", ""));

        var exception = Record.Exception(() => filyTestServer.Services);

        Assert.Contains("Fily__DataProtection__KeyEncryptionKey", exception?.ToString());
    }

    /// <summary>A host with another KEK than the one that encrypted the stored keys does not start.</summary>
    [Fact]
    public async Task DoesNotStartWithTheWrongKey()
    {
        var xmlRepository = new InMemoryXmlRepository();
        await using (var firstPod = Server(xmlRepository))
        {
            Protect(firstPod, "secret");
        }

        await using var secondPod = Server(xmlRepository, ("Fily:DataProtection:KeyEncryptionKey", _otherKeyEncryptionKey));
        var exception = Record.Exception(() => secondPod.Services);

        Assert.Contains(KeyEncryptionKeyId(FilyTestServer.KeyEncryptionKey), exception?.ToString());
    }

    /// <summary>
    /// After a rotation the new KEK encrypts a new default key at once, and data protected before
    /// stays readable while the old KEK is listed as a previous key.
    /// </summary>
    [Fact]
    public async Task RotatesTheKeyWithoutLosingData()
    {
        var xmlRepository = new InMemoryXmlRepository();
        string protectedBefore;
        await using (var firstPod = Server(xmlRepository))
        {
            protectedBefore = Protect(firstPod, "before");
        }

        await using var rotatedPod = Server(
            xmlRepository,
            ("Fily:DataProtection:KeyEncryptionKey", _otherKeyEncryptionKey),
            ("Fily:DataProtection:PreviousKeyEncryptionKeys", FilyTestServer.KeyEncryptionKey));

        Assert.Equal("before", Unprotect(rotatedPod, protectedBefore));
        Assert.Equal(KeyEncryptionKeyId(_otherKeyEncryptionKey), KeyEncryptionKeyIdOf(rotatedPod, Protect(rotatedPod, "after")));
    }

    /// <summary>
    /// After an upgrade the unencrypted keys from before stay readable, a new encrypted key becomes
    /// the default, and unencrypted keys that have expired are deleted.
    /// </summary>
    [Fact]
    public async Task UpgradesUnencryptedKeys()
    {
        var xmlRepository = new InMemoryXmlRepository();
        var protectedBefore = ProtectWithUnencryptedKeys(xmlRepository, "before");
        Assert.Equal(2, xmlRepository.GetAllElements().Count(e => e.Descendants().Any(d => d.Name.LocalName == "masterKey")));

        await using var filyTestServer = Server(xmlRepository);

        Assert.Equal("before", Unprotect(filyTestServer, protectedBefore));
        Assert.Equal(KeyEncryptionKeyId(FilyTestServer.KeyEncryptionKey), KeyEncryptionKeyIdOf(filyTestServer, Protect(filyTestServer, "after")));
        Assert.Single(xmlRepository.GetAllElements(), e => e.Descendants().Any(d => d.Name.LocalName == "masterKey"));
    }

    /// <summary>
    /// A key made in advance under no or an old KEK is revoked, so it never becomes the default;
    /// the unencrypted key in use is not revoked, so data it protected stays readable.
    /// </summary>
    [Fact]
    public async Task RevokesKeysMadeInAdvanceUnderAnotherKey()
    {
        var xmlRepository = new InMemoryXmlRepository();
        var protectedBefore = ProtectWithUnencryptedKeys(xmlRepository, "before");
        var services = new ServiceCollection();
        services.AddDataProtection().SetApplicationName("Fily");
        services.Configure<KeyManagementOptions>(keyManagementOptions => keyManagementOptions.XmlRepository = xmlRepository);
        await using (var serviceProvider = services.BuildServiceProvider())
        {
            serviceProvider.GetRequiredService<IKeyManager>().CreateNewKey(DateTimeOffset.UtcNow.AddDays(1), DateTimeOffset.UtcNow.AddDays(91));
        }

        await using var filyTestServer = Server(xmlRepository);

        var keys = filyTestServer.Services.GetRequiredService<IKeyManager>().GetAllKeys();
        Assert.True(Assert.Single(keys, k => k.ActivationDate > DateTimeOffset.UtcNow).IsRevoked);
        Assert.DoesNotContain(keys, k => k.ActivationDate <= DateTimeOffset.UtcNow && k.IsRevoked);
        Assert.Equal("before", Unprotect(filyTestServer, protectedBefore));
        Assert.Equal(KeyEncryptionKeyId(FilyTestServer.KeyEncryptionKey), KeyEncryptionKeyIdOf(filyTestServer, Protect(filyTestServer, "after")));
    }

    /// <summary>The KEK file is created only when that is switched on, then read again at the next start.</summary>
    [Fact]
    public void CreatesTheKeyFileOnlyWhenAsked()
    {
        var directory = Directory.CreateTempSubdirectory("fily-kek-");
        try
        {
            var keyFile = Path.Combine(directory.FullName, "keys", "kek");
            Assert.Throws<InvalidOperationException>(() => Load(("KeyEncryptionKeyFile", keyFile)));

            var created = Load(("KeyEncryptionKeyFile", keyFile), ("GenerateKeyEncryptionKey", "true"));
            var loaded = Load(("KeyEncryptionKeyFile", keyFile), ("GenerateKeyEncryptionKey", "true"));

            Assert.Equal(Path.GetFullPath(keyFile), created.GeneratedFile);
            Assert.Null(loaded.GeneratedFile);
            Assert.Equal(created.Current.Id, loaded.Current.Id);
            if (!OperatingSystem.IsWindows())
            {
                Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(keyFile));
            }
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    /// <summary>A key that is not 32 bytes in Base64 is refused.</summary>
    /// <param name="keyText">The configured key.</param>
    [Theory]
    [InlineData("not base64!")]
    [InlineData("c2hvcnQ=")]
    public void RefusesInvalidKeys(string keyText)
    {
        Assert.Throws<InvalidOperationException>(() => Load(("KeyEncryptionKey", keyText)));
    }

    private static FilyTestServer Server(InMemoryXmlRepository xmlRepository, params (string Key, string Value)[] settings)
    {
        return new FilyTestServer(
            Path.Combine(Path.GetTempPath(), "fily-no-plugins"),
            settings.ToDictionary(s => s.Key, s => s.Value),
            fakeMetadataAndLeases: true,
            fakeBlobs: true)
        {
            XmlRepository = xmlRepository,
        };
    }

    private static KeyEncryptionKeyRing Load(params (string Key, string Value)[] settings)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(settings.Select(s => KeyValuePair.Create(KeyEncryptionKeyRing.SectionName + ":" + s.Key, (string?)s.Value)))
            .Build();
        return KeyEncryptionKeyRing.Load(configuration);
    }

    private static string KeyEncryptionKeyId(string keyText)
    {
        return KeyEncryptionKey.Parse(keyText, "test").Id;
    }

    private static ISecureDataFormat<AuthenticationTicket> SessionFormat(FilyTestServer filyTestServer)
    {
        return filyTestServer.Services.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>().Get(IdentityDefaults.SessionScheme).TicketDataFormat;
    }

    private static string Protect(FilyTestServer filyTestServer, string text)
    {
        return filyTestServer.Services.GetRequiredService<IDataProtectionProvider>().CreateProtector(Purpose).Protect(text);
    }

    private static string Unprotect(FilyTestServer filyTestServer, string protectedText)
    {
        return filyTestServer.Services.GetRequiredService<IDataProtectionProvider>().CreateProtector(Purpose).Unprotect(protectedText);
    }

    /// <summary>Finds which KEK encrypts the key that protected the text (the key id follows the 4-byte magic header).</summary>
    private static string? KeyEncryptionKeyIdOf(FilyTestServer filyTestServer, string protectedText)
    {
        var keyId = new Guid(Microsoft.AspNetCore.WebUtilities.WebEncoders.Base64UrlDecode(protectedText).AsSpan(4, 16));
        var keyElement = filyTestServer.XmlRepository.GetAllElements().Single(e => e.Name == "key" && (Guid?)e.Attribute("id") == keyId);
        return (string?)keyElement.Descendants(AesGcmXmlDecryptor.ElementName).SingleOrDefault()?.Attribute(AesGcmXmlDecryptor.KeyEncryptionKeyAttribute);
    }

    /// <summary>Writes keys the way Fily did before it encrypted them: one expired, one in use, and protects a text with the latter.</summary>
    /// <param name="xmlRepository">Where to write the keys.</param>
    /// <param name="text">The text to protect.</param>
    /// <returns>The protected text.</returns>
    internal static string ProtectWithUnencryptedKeys(InMemoryXmlRepository xmlRepository, string text)
    {
        var services = new ServiceCollection();
        services.AddDataProtection().SetApplicationName("Fily");
        services.Configure<KeyManagementOptions>(keyManagementOptions => keyManagementOptions.XmlRepository = xmlRepository);
        using var serviceProvider = services.BuildServiceProvider();
        var keyManager = serviceProvider.GetRequiredService<IKeyManager>();
        var now = DateTimeOffset.UtcNow;
        keyManager.CreateNewKey(now.AddDays(-100), now.AddDays(-10));
        keyManager.CreateNewKey(now.AddDays(-1), now.AddDays(89));
        return serviceProvider.GetRequiredService<IDataProtectionProvider>().CreateProtector(Purpose).Protect(text);
    }
}
