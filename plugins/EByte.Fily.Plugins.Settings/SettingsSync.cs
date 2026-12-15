using System.Security.Cryptography;
using EByte.Fily.Contracts;
using EByte.Fily.Contracts.Settings;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Logging;

namespace EByte.Fily.Plugins.Settings;

/// <summary>
/// Keeps this pod's settings page layer equal to the settings store: loads it before the feature
/// plug-ins start, again on every <see cref="ChangedTopic"/> event, and after the event bus reconnects.
/// </summary>
public sealed class SettingsSync : IInfrastructureInitializer, IDisposable
{
    /// <summary>The topic a pod publishes on after it saved settings; the payload holds the new version.</summary>
    public const string ChangedTopic = "settings.changed";

    private readonly IFilyStores _filyStores;
    private readonly ISettingsLayer _settingsLayer;
    private readonly IDataProtector _dataProtector;
    private readonly ILogger<SettingsSync> _logger;
    private readonly SemaphoreSlim _reloadGate = new(1, 1);
    private readonly List<IDisposable> _subscriptions = [];
    private long _version = -1;

    /// <summary>Creates the sync.</summary>
    /// <param name="filyStores">The settings store and the event bus.</param>
    /// <param name="settingsLayer">The host's settings page layer.</param>
    /// <param name="dataProtectionProvider">Encrypts and decrypts secrets.</param>
    /// <param name="logger">The logger.</param>
    public SettingsSync(IFilyStores filyStores, ISettingsLayer settingsLayer, IDataProtectionProvider dataProtectionProvider, ILogger<SettingsSync> logger)
    {
        _filyStores = filyStores;
        _settingsLayer = settingsLayer;
        _dataProtector = dataProtectionProvider.CreateProtector("Fily.Settings.Secrets");
        _logger = logger;
    }

    /// <summary>Gets the version of the settings this pod has applied.</summary>
    public long Version => Interlocked.Read(ref _version);

    /// <inheritdoc />
    public async Task InitializeAsync(CancellationToken cancellationToken)
    {
        // Subscribe before loading, so no change slips through in between.
        _subscriptions.Add(_filyStores.Events.Subscribe(ChangedTopic, (eventMessage, eventCancellationToken) =>
        {
            return ReloadAsync(eventCancellationToken);
        }));
        _subscriptions.Add(_filyStores.Events.SubscribeConnected(ReloadAsync));
        await ReloadAsync(cancellationToken);
    }

    /// <summary>Encrypts a secret for the settings store.</summary>
    /// <param name="value">The secret.</param>
    /// <returns>The encrypted text.</returns>
    public string Protect(string value)
    {
        return _dataProtector.Protect(value);
    }

    /// <summary>Loads the settings store and applies it to this pod, unless this pod already has its version.</summary>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>A task that completes when the settings are applied.</returns>
    public async Task ReloadAsync(CancellationToken cancellationToken)
    {
        await _reloadGate.WaitAsync(cancellationToken);
        try
        {
            var storedSettings = await _filyStores.Settings.LoadAsync(cancellationToken);
            if (storedSettings.Version == Version)
            {
                return;
            }

            var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var storedSetting in storedSettings.Settings)
            {
                if (Reveal(storedSetting) is { } value)
                {
                    values[storedSetting.Key] = value;
                }
            }

            _settingsLayer.Apply(values);
            Interlocked.Exchange(ref _version, storedSettings.Version);
        }
        finally
        {
            _reloadGate.Release();
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        foreach (var subscription in _subscriptions)
        {
            subscription.Dispose();
        }

        _reloadGate.Dispose();
    }

    private string? Reveal(StoredSetting storedSetting)
    {
        if (!storedSetting.IsSecret)
        {
            return storedSetting.Value;
        }

        try
        {
            return _dataProtector.Unprotect(storedSetting.Value);
        }
        catch (CryptographicException ex)
        {
            SettingsLog.SecretUnreadable(_logger, ex, storedSetting.Key);
            return null;
        }
    }
}
