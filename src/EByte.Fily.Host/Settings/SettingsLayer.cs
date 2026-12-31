using System.ComponentModel.DataAnnotations;
using System.Reflection;
using System.Runtime.CompilerServices;
using EByte.Fily.Contracts;
using EByte.Fily.Contracts.Problems;
using EByte.Fily.Contracts.Settings;
using EByte.Fily.Host.Hosting;
using EByte.Fily.Host.Users;
using EByte.Splicer;
using Microsoft.Extensions.Configuration.CommandLine;
using Microsoft.Extensions.Configuration.EnvironmentVariables;
using Microsoft.Extensions.Configuration.Json;

namespace EByte.Fily.Host.Settings;

/// <summary>
/// The host's part of the settings: the configuration layer of the settings page, the settings the
/// loaded plug-ins declare, and where each value comes from. Plug-ins reach it as <see cref="ISettingsLayer"/>.
/// </summary>
internal sealed class SettingsLayer : ISettingsLayer
{
    /// <summary>The plug-in key under which Fily's own settings appear.</summary>
    public const string HostKey = "Fily";

    // Fily's own settings classes; the host is never unloaded, so keeping its types is fine.
    private static readonly Type[] _hostSettingsTypes = [typeof(UserSettings)];

    private readonly IConfigurationRoot _configurationRoot;
    private readonly SettingsConfigurationProvider _settingsConfigurationProvider;
    private readonly PluginHost _pluginHost;
    private readonly ILogger<SettingsLayer> _logger;
    private readonly Lock _sectionsLock = new();
    private Dictionary<string, IReadOnlyList<SettingsSection>> _sectionsByPlugin = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Creates the layer and starts following which plug-ins are loaded.</summary>
    /// <param name="configuration">The host's configuration, which contains <paramref name="settingsConfigurationProvider"/>.</param>
    /// <param name="settingsConfigurationProvider">The layer of the settings page.</param>
    /// <param name="pluginHost">The plug-in host.</param>
    /// <param name="logger">The logger.</param>
    public SettingsLayer(IConfiguration configuration, SettingsConfigurationProvider settingsConfigurationProvider, PluginHost pluginHost, ILogger<SettingsLayer> logger)
    {
        _configurationRoot = (IConfigurationRoot)configuration;
        _settingsConfigurationProvider = settingsConfigurationProvider;
        _pluginHost = pluginHost;
        _logger = logger;
        _sectionsByPlugin[HostKey] = SettingsSchemaReader.Read(HostKey, PluginStage.Infrastructure, _hostSettingsTypes);
        pluginHost.PluginLoaded += OnPluginLoaded;
        pluginHost.PluginUnloading += OnPluginUnloading;
    }

    /// <inheritdoc />
    public IReadOnlyList<SettingsSection> Sections
    {
        get
        {
            lock (_sectionsLock)
            {
                return _sectionsByPlugin.Values.SelectMany(s => s)
                    .OrderBy(s => s.PluginKey == HostKey ? 0 : 1)
                    .ThenBy(s => s.PluginKey, StringComparer.OrdinalIgnoreCase)
                    .ThenBy(s => s.Section, StringComparer.OrdinalIgnoreCase)
                    .ToList();
            }
        }
    }

    /// <inheritdoc />
    public SettingValue Describe(string key)
    {
        var providers = _configurationRoot.Providers.ToList();
        var layerIndex = providers.IndexOf(_settingsConfigurationProvider);
        for (var index = providers.Count - 1; index >= 0; index--)
        {
            if (!providers[index].TryGet(key, out var value))
            {
                continue;
            }

            if (index > layerIndex)
            {
                return new SettingValue(value, SettingSource.Deployment, LockName(providers[index], key));
            }

            return new SettingValue(value, index == layerIndex ? SettingSource.Ui : SettingSource.File, null);
        }

        return new SettingValue(null, SettingSource.Default, null);
    }

    /// <inheritdoc />
    public IReadOnlyList<FieldProblem> Validate(string section, IReadOnlyDictionary<string, string?> values)
    {
        var settingsSection = Sections.FirstOrDefault(s => string.Equals(s.Section, section, StringComparison.OrdinalIgnoreCase));
        var isHost = settingsSection?.PluginKey == HostKey;
        if (settingsSection is null || (!isHost && !_pluginHost.IsLoaded(settingsSection.PluginKey)))
        {
            throw new ProblemException(FilyProblems.NotFound);
        }

        var proposed = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        foreach (var (key, value) in _configurationRoot.GetSection(section).AsEnumerable())
        {
            proposed[key] = value;
        }

        foreach (var (key, value) in values)
        {
            proposed[key] = value ?? ValueBelowLayer(key);
        }

        if (isHost)
        {
            return ValidateWith(_hostSettingsTypes.First(t => string.Equals(t.GetCustomAttribute<SettingsAttribute>()!.Section, section, StringComparison.OrdinalIgnoreCase)), section, proposed);
        }

        var assembly = _pluginHost.GetPluginServices(settingsSection.PluginKey).GetService<PluginInfo>()?.Assembly;
        return assembly is null ? [] : ValidateWith(SettingsSchemaReader.FindType(assembly, section), section, proposed);
    }

    /// <inheritdoc />
    public void Apply(IReadOnlyDictionary<string, string> values)
    {
        var before = _settingsConfigurationProvider.Snapshot();
        _settingsConfigurationProvider.Replace(values);
        var changedKeys = before.Keys.Union(values.Keys, StringComparer.OrdinalIgnoreCase)
            .Where(k => !before.TryGetValue(k, out var oldValue) || !values.TryGetValue(k, out var newValue) || oldValue != newValue)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var pluginKeys = Sections
            .Where(s => s.Stage == PluginStage.Feature)
            .Where(s => s.Settings.Any(d => d.RequiresRestart && changedKeys.Contains(d.Key) && Describe(d.Key).Source != SettingSource.Deployment))
            .Select(s => s.PluginKey)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        foreach (var pluginKey in pluginKeys)
        {
            // Splicer waits for the plug-in's running requests, so the caller (an event handler) must not.
            _ = Task.Run(() => Reload(pluginKey));
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static List<FieldProblem> ValidateWith(Type? type, string section, Dictionary<string, string?> proposed)
    {
        if (type is null)
        {
            return [];
        }

        var options = Activator.CreateInstance(type)!;
        try
        {
            new ConfigurationBuilder().AddInMemoryCollection(proposed).Build().GetSection(section).Bind(options);
        }
        catch (InvalidOperationException)
        {
            return FindUnconvertibleValues(type, section, proposed);
        }

        // Not Validator.TryValidateObject: its attribute cache would keep the plug-in's type for good.
        var problems = new List<FieldProblem>();
        foreach (var property in type.GetProperties())
        {
            // A setting the page hides keeps whatever it has: a required password of a switched-off sign-in must not block saving.
            if (property.GetCustomAttribute<VisibleWhenAttribute>() is { } visibleWhenAttribute
                && !Equals(type.GetProperty(visibleWhenAttribute.PropertyName)?.GetValue(options), visibleWhenAttribute.Value))
            {
                continue;
            }

            var validationContext = new ValidationContext(options) { MemberName = property.Name, DisplayName = property.GetCustomAttribute<SettingAttribute>()?.Title ?? property.Name };
            var value = property.GetValue(options);
            foreach (var validationAttribute in property.GetCustomAttributes(typeof(ValidationAttribute), inherit: true).Cast<ValidationAttribute>())
            {
                if (validationAttribute.GetValidationResult(value, validationContext) is { } validationResult)
                {
                    problems.Add(Problem(section + ":" + property.Name, validationResult.ErrorMessage));
                }
            }
        }

        // Rules over several settings run once each setting is valid on its own, as Validator does it.
        if (problems.Count == 0 && options is IValidatableObject validatableObject)
        {
            var validationContext = new ValidationContext(options) { DisplayName = type.Name };
            // A rule over several settings appears once for each of them.
            problems.AddRange(validatableObject.Validate(validationContext).SelectMany(r =>
                r.MemberNames.Select(m => section + ":" + m).DefaultIfEmpty().Select(k => Problem(k, r.ErrorMessage))));
        }

        return problems;
    }

    // Binds one setting at a time, to tell which values do not fit their type, such as "many" for a number.
    private static List<FieldProblem> FindUnconvertibleValues(Type type, string section, Dictionary<string, string?> proposed)
    {
        var problems = new List<FieldProblem>();
        foreach (var property in type.GetProperties())
        {
            var key = section + ":" + property.Name;
            var values = proposed.Where(p => p.Key.StartsWith(key, StringComparison.OrdinalIgnoreCase)).ToDictionary();
            try
            {
                new ConfigurationBuilder().AddInMemoryCollection(values).Build().GetSection(section).Bind(Activator.CreateInstance(type)!);
            }
            catch (InvalidOperationException)
            {
                var title = property.GetCustomAttribute<SettingAttribute>()?.Title ?? property.Name;
                problems.Add(Problem(key, $"{title} must be {Describe(property.PropertyType)}."));
            }
        }

        return problems.Count > 0 ? problems : [Problem(null, "These settings cannot be read.")];
    }

    // The plug-in wrote the sentence, so it stays English under the general code.
    private static FieldProblem Problem(string? key, string? message)
    {
        return new FieldProblem(key, message is null ? FilyProblems.InvalidValue : new ProblemType(FilyProblems.InvalidValue.Code, FilyProblems.InvalidValue.Status, message));
    }

    private static string Describe(Type propertyType)
    {
        var valueType = Nullable.GetUnderlyingType(propertyType) ?? propertyType;
        return valueType.IsEnum ? "one of " + string.Join(", ", Enum.GetNames(valueType))
            : valueType == typeof(bool) ? "true or false"
            : Type.GetTypeCode(valueType) is TypeCode.Single or TypeCode.Double or TypeCode.Decimal ? "a number"
            : Type.GetTypeCode(valueType) is >= TypeCode.SByte and <= TypeCode.UInt64 ? "a whole number"
            : "a valid value";
    }

    private static string LockName(IConfigurationProvider configurationProvider, string key)
    {
        return configurationProvider switch
        {
            EnvironmentVariablesConfigurationProvider => key.Replace(":", "__", StringComparison.Ordinal),
            CommandLineConfigurationProvider => "--" + key,
            JsonConfigurationProvider jsonConfigurationProvider => jsonConfigurationProvider.Source.Path ?? "a settings file",
            _ => configurationProvider.GetType().Name,
        };
    }

    private string? ValueBelowLayer(string key)
    {
        var providers = _configurationRoot.Providers.ToList();
        for (var index = providers.IndexOf(_settingsConfigurationProvider) - 1; index >= 0; index--)
        {
            if (providers[index].TryGet(key, out var value))
            {
                return value;
            }
        }

        return null;
    }

    private void Reload(string pluginKey)
    {
        try
        {
            SettingsLog.ReloadingPlugin(_logger, pluginKey);
            _pluginHost.Reload(pluginKey);
        }
        catch (Exception ex)
        {
            SettingsLog.ReloadFailed(_logger, ex, pluginKey);
        }
    }

    private void OnPluginLoaded(object? sender, PluginEventArgs e)
    {
        if (e.Plugin.IsContractPackage)
        {
            return;
        }

        IReadOnlyList<SettingsSection> sections;
        try
        {
            var assembly = _pluginHost.GetPluginServices(e.Plugin.Key).GetService<PluginInfo>()?.Assembly;
            var stage = PluginHostExtensions.IsInfrastructure(e.Plugin) ? PluginStage.Infrastructure : PluginStage.Feature;
            sections = assembly is null ? [] : SettingsSchemaReader.Read(e.Plugin.Key, stage, assembly);
        }
        catch (Exception ex)
        {
            SettingsLog.SchemaUnreadable(_logger, ex, e.Plugin.Key);
            return;
        }

        lock (_sectionsLock)
        {
            _sectionsByPlugin = new Dictionary<string, IReadOnlyList<SettingsSection>>(_sectionsByPlugin, StringComparer.OrdinalIgnoreCase) { [e.Plugin.Key] = sections };
        }
    }

    private void OnPluginUnloading(object? sender, PluginEventArgs e)
    {
        lock (_sectionsLock)
        {
            var sectionsByPlugin = new Dictionary<string, IReadOnlyList<SettingsSection>>(_sectionsByPlugin, StringComparer.OrdinalIgnoreCase);
            sectionsByPlugin.Remove(e.Plugin.Key);
            _sectionsByPlugin = sectionsByPlugin;
        }
    }
}
