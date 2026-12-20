using System.Xml.Linq;
using EByte.Fily.Contracts.Coordination;
using EByte.Fily.Contracts.DataProtection;
using EByte.Fily.Host.Roles;
using Microsoft.AspNetCore.DataProtection.KeyManagement;

namespace EByte.Fily.Host.DataProtection;

/// <summary>
/// Keeps the stored Data Protection keys in line with the key encryption key (KEK). At start, before
/// the first request, it refuses to run if a key in use is encrypted with a KEK that is not
/// configured, and makes a new default key under the current KEK if the default is unencrypted
/// (from before Fily encrypted keys) or under a previous KEK. Then, and once a day, it deletes
/// unencrypted keys that have expired. A lease lets one pod at a time change the keys.
/// </summary>
internal sealed class DataProtectionKeyMaintenance : BackgroundService
{
    private const string LeaseName = "data-protection:keys";
    private static readonly TimeSpan _interval = TimeSpan.FromDays(1);
    private static readonly TimeSpan _keyLifetime = TimeSpan.FromDays(90);

    private readonly IKeyManager _keyManager;
    private readonly KeyEncryptionKeyRing _keyEncryptionKeyRing;
    private readonly ILeaseProvider _leaseProvider;
    private readonly InfrastructureRoleLookup _infrastructureRoleLookup;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<DataProtectionKeyMaintenance> _logger;

    /// <summary>Creates the maintenance.</summary>
    /// <param name="keyManager">The Data Protection key manager.</param>
    /// <param name="keyEncryptionKeyRing">The configured key encryption keys.</param>
    /// <param name="leaseProvider">The lease provider.</param>
    /// <param name="infrastructureRoleLookup">Gives the store of the keys.</param>
    /// <param name="timeProvider">The clock.</param>
    /// <param name="logger">Logs what changed.</param>
    public DataProtectionKeyMaintenance(
        IKeyManager keyManager,
        KeyEncryptionKeyRing keyEncryptionKeyRing,
        ILeaseProvider leaseProvider,
        InfrastructureRoleLookup infrastructureRoleLookup,
        TimeProvider timeProvider,
        ILogger<DataProtectionKeyMaintenance> logger)
    {
        _keyManager = keyManager;
        _keyEncryptionKeyRing = keyEncryptionKeyRing;
        _leaseProvider = leaseProvider;
        _infrastructureRoleLookup = infrastructureRoleLookup;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    /// <inheritdoc />
    public override async Task StartAsync(CancellationToken cancellationToken)
    {
        if (_keyEncryptionKeyRing.GeneratedFile is not null)
        {
            DataProtectionLog.KeyEncryptionKeyGenerated(_logger, _keyEncryptionKeyRing.GeneratedFile);
        }

        await RunOnceAsync(waitForLease: true, cancellationToken);
        await base.StartAsync(cancellationToken);
    }

    /// <summary>Checks the keys and fixes what needs fixing.</summary>
    /// <param name="waitForLease">Whether to wait while another pod holds the lease, instead of skipping the run.</param>
    /// <param name="cancellationToken">Cancels the run.</param>
    /// <returns>A task that completes when the run is done.</returns>
    /// <exception cref="InvalidOperationException">A key in use is encrypted with a key encryption key that is not configured.</exception>
    public async Task RunOnceAsync(bool waitForLease, CancellationToken cancellationToken)
    {
        ThrowIfKeyEncryptionKeyMissing();

        var lease = await _leaseProvider.TryAcquireAsync(LeaseName, cancellationToken);
        while (lease is null && waitForLease)
        {
            // Another pod is at it; wait, so this pod sees its new default key before the first request.
            await Task.Delay(TimeSpan.FromSeconds(1), _timeProvider, cancellationToken);
            lease = await _leaseProvider.TryAcquireAsync(LeaseName, cancellationToken);
        }

        if (lease is null)
        {
            return;
        }

        await using (lease)
        {
            MakeDefaultKeyCurrent();
            DeleteExpiredUnencryptedKeys();
        }
    }

    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var periodicTimer = new PeriodicTimer(_interval, _timeProvider);
        while (await periodicTimer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await RunOnceAsync(waitForLease: false, stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                DataProtectionLog.MaintenanceFailed(_logger, ex);
            }
        }
    }

    private void ThrowIfKeyEncryptionKeyMissing()
    {
        var now = _timeProvider.GetUtcNow();
        var keyEncryptionKeyIds = ReadKeyEncryptionKeyIds();
        var missing = _keyManager.GetAllKeys()
            .Where(k => !k.IsRevoked && k.ExpirationDate > now)
            .Select(k => keyEncryptionKeyIds.GetValueOrDefault(k.KeyId))
            .Where(id => id is not null && _keyEncryptionKeyRing.Find(id) is null)
            .Distinct()
            .ToList();
        if (missing.Count > 0)
        {
            throw new InvalidOperationException(
                $"Data Protection keys in use are encrypted with the key encryption key(s) {string.Join(", ", missing)}, which are not "
                + "configured: the key is wrong, or a previous key is missing after a rotation. Set the key that encrypted them as "
                + "Fily:DataProtection:KeyEncryptionKey or in Fily:DataProtection:PreviousKeyEncryptionKeys. Fily does not start, "
                + "because it would otherwise lose every session and stored secret.");
        }
    }

    private void MakeDefaultKeyCurrent()
    {
        var now = _timeProvider.GetUtcNow();
        var currentId = _keyEncryptionKeyRing.Current.Id;
        var keyEncryptionKeyIds = ReadKeyEncryptionKeyIds();
        var keys = _keyManager.GetAllKeys().Where(k => !k.IsRevoked && k.ExpirationDate > now).ToList();
        bool IsCurrent(IKey key)
        {
            return keyEncryptionKeyIds.GetValueOrDefault(key.KeyId) == currentId;
        }

        // A key made in advance under an old KEK would become the default later; nothing used it yet.
        foreach (var futureKey in keys.Where(k => k.ActivationDate > now && !IsCurrent(k)))
        {
            _keyManager.RevokeKey(futureKey.KeyId, "Not encrypted with the current key encryption key");
        }

        var defaultKey = keys.Where(k => k.ActivationDate <= now).MaxBy(k => k.ActivationDate);
        if (defaultKey is null || !IsCurrent(defaultKey))
        {
            _keyManager.CreateNewKey(now, now + _keyLifetime);
            DataProtectionLog.KeyCreated(_logger, currentId);
        }
    }

    private void DeleteExpiredUnencryptedKeys()
    {
        var now = _timeProvider.GetUtcNow();
        var keyEncryptionKeyIds = ReadKeyEncryptionKeyIds();
        var expiredUnencrypted = _keyManager.GetAllKeys()
            .Where(k => k.ExpirationDate <= now && keyEncryptionKeyIds.TryGetValue(k.KeyId, out var id) && id is null)
            .Select(k => k.KeyId)
            .ToHashSet();
        if (expiredUnencrypted.Count > 0
            // XmlKeyManager has DeleteKeys but does not implement IDeletableKeyManager.
            && _keyManager is XmlKeyManager xmlKeyManager
            && xmlKeyManager.DeleteKeys(k => expiredUnencrypted.Contains(k.KeyId)))
        {
            DataProtectionLog.UnencryptedKeysDeleted(_logger);
        }
    }

    /// <summary>Maps every stored key's id to the id of the KEK that encrypts it, or <see langword="null"/> if it is unencrypted.</summary>
    private Dictionary<Guid, string?> ReadKeyEncryptionKeyIds()
    {
        return _infrastructureRoleLookup.Get<IDataProtectionKeyStore>().GetAllElements()
            .Where(e => e.Name == "key" && e.Attribute("id") is not null)
            .GroupBy(e => (Guid)e.Attribute("id")!)
            .ToDictionary(
                g => g.Key,
                g => g.First().Descendants(AesGcmXmlDecryptor.ElementName)
                    .Select(d => (string?)d.Attribute(AesGcmXmlDecryptor.KeyEncryptionKeyAttribute))
                    .FirstOrDefault());
    }
}
