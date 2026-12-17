using System.Security.Cryptography;
using EByte.Fily.Contracts;
using EByte.Fily.Contracts.Messaging;
using EByte.Fily.Contracts.Settings;
using EByte.Fily.Plugins.Settings.Storage;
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

    private readonly IEventBus _eventBus;
    private readonly SettingsStore _settingsStore;
    private readonly ISettingsLayer _settingsLayer;
    private readonly IDataProtector _dataProtector;
    private readonly ILogger<SettingsSync> _logger;
    private readonly SemaphoreSlim _reloadGate = new(1, 1);
    private readonly List<IDisposable> _subscriptions = [];
    private long _version = -1;

    /// <summary>Creates the sync.</summary>
    /// <param name="eventBus">The event bus.</param>
    /// <param name="settingsStore">The saved values.</param>
    /// <param name="settingsLayer">The host's settings page layer.</param>
    /// <param name="dataProtectionProvider">Encrypts and decrypts secrets.</param>
    /// <param name="logger">The logger.</param>
    public SettingsSync(IEventBus eventBus, SettingsStore settingsStore, ISettingsLayer settingsLayer, IDataProtectionProvider dataProtectionProvider, ILogger<SettingsSync> logger)
    {
        _eventBus = eventBus;
        _settingsStore = settingsStore;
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
        _subscriptions.Add(_eventBus.Subscribe(ChangedTopic, (eventMessage, eventCancellationToken) =>
        {
            return ReloadAsync(eventCancellationToken);
        }));
        _subscriptions.Add(_eventBus.SubscribeConnected(ReloadAsync));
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
            var (version, savedSettings) = await _settingsStore.LoadAsync(cancellationToken);
            if (version == Version)
            {
                return;
            }

            var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var savedSetting in savedSettings)
            {
                if (Reveal(savedSetting) is { } value)
                {
                    values[savedSetting.Key] = value;
                }
            }

            _settingsLayer.Apply(values);
            Interlocked.Exchange(ref _version, version);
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

    private string? Reveal(SavedSetting savedSetting)
    {
        if (!savedSetting.IsSecret)
        {
            return savedSetting.Value;
        }

        try
        {
            return _dataProtector.Unprotect(savedSetting.Value);
        }
        catch (CryptographicException ex)
        {
            SettingsLog.SecretUnreadable(_logger, ex, savedSetting.Key);
            return null;
        }
    }
}
