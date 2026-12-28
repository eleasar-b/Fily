using System.Globalization;
using System.Reflection;
using System.Runtime.CompilerServices;
using EByte.Fily.Contracts;
using EByte.Fily.Contracts.Settings;

namespace EByte.Fily.Host.Settings;

/// <summary>
/// Reads the <see cref="SettingsAttribute"/> classes of a plug-in into plain data. It touches plug-in
/// types, so it keeps nothing and is never inlined into a caller that outlives the plug-in.
/// </summary>
internal static class SettingsSchemaReader
{
    /// <summary>Reads every settings class of a plug-in assembly.</summary>
    /// <param name="pluginKey">The plug-in's key.</param>
    /// <param name="stage">The plug-in's load phase.</param>
    /// <param name="assembly">The plug-in's assembly.</param>
    /// <returns>One section per settings class.</returns>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static IReadOnlyList<SettingsSection> Read(string pluginKey, PluginStage stage, Assembly assembly)
    {
        return Read(pluginKey, stage, assembly.GetExportedTypes());
    }

    /// <summary>Reads the settings classes among some types.</summary>
    /// <param name="pluginKey">The key of the plug-in, or of Fily itself, that declares them.</param>
    /// <param name="stage">The load phase.</param>
    /// <param name="types">The types; those without <see cref="SettingsAttribute"/> are skipped.</param>
    /// <returns>One section per settings class.</returns>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static IReadOnlyList<SettingsSection> Read(string pluginKey, PluginStage stage, IEnumerable<Type> types)
    {
        return types
            .Select(t => (Type: t, Attribute: t.GetCustomAttribute<SettingsAttribute>()))
            .Where(t => t.Attribute is not null)
            .Select(t => new SettingsSection(
                pluginKey,
                t.Attribute!.Section,
                t.Attribute.Title ?? pluginKey,
                stage,
                ReadSettings(t.Type, t.Attribute.Section, stage),
                t.Type.GetCustomAttribute<SettingsActionAttribute>() is { } a ? new SettingsAction(a.Title, a.Path, a.SuccessMessage) : null))
            .ToList();
    }

    /// <summary>Finds the settings class that binds to a section.</summary>
    /// <param name="assembly">The plug-in's assembly.</param>
    /// <param name="section">The configuration section.</param>
    /// <returns>The class, or <see langword="null"/>.</returns>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static Type? FindType(Assembly assembly, string section)
    {
        return assembly.GetExportedTypes().FirstOrDefault(t => string.Equals(t.GetCustomAttribute<SettingsAttribute>()?.Section, section, StringComparison.OrdinalIgnoreCase));
    }

    private static List<SettingDefinition> ReadSettings(Type type, string section, PluginStage stage)
    {
        var defaults = Activator.CreateInstance(type);
        var settings = new List<SettingDefinition>();
        foreach (var propertyInfo in type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            if (propertyInfo.GetCustomAttribute<SettingAttribute>() is not { } settingAttribute)
            {
                continue;
            }

            var valueType = Nullable.GetUnderlyingType(propertyInfo.PropertyType) ?? propertyInfo.PropertyType;
            var requiresRestart = propertyInfo.IsDefined(typeof(RequiresRestartAttribute));
            // Infrastructure plug-ins are never reloaded, so what they read only at start is bootstrap.
            var isBootstrap = propertyInfo.IsDefined(typeof(BootstrapAttribute)) || (requiresRestart && stage == PluginStage.Infrastructure);
            settings.Add(new SettingDefinition(
                section + ":" + propertyInfo.Name,
                settingAttribute.Title,
                settingAttribute.Description,
                ToSettingType(valueType),
                valueType.IsEnum ? Enum.GetNames(valueType) : [],
                ToText(propertyInfo.GetValue(defaults)),
                propertyInfo.IsDefined(typeof(SecretAttribute)),
                requiresRestart && !isBootstrap,
                isBootstrap,
                ReadCondition(type, section, propertyInfo)));
        }

        return settings;
    }

    private static SettingCondition? ReadCondition(Type type, string section, PropertyInfo propertyInfo)
    {
        if (propertyInfo.GetCustomAttribute<VisibleWhenAttribute>() is not { } visibleWhenAttribute)
        {
            return null;
        }

        if (type.GetProperty(visibleWhenAttribute.PropertyName)?.IsDefined(typeof(SettingAttribute)) != true)
        {
            throw new InvalidOperationException($"{type.FullName}.{propertyInfo.Name} is visible when {visibleWhenAttribute.PropertyName} has a value, but {visibleWhenAttribute.PropertyName} is no setting of the class.");
        }

        return new SettingCondition(section + ":" + visibleWhenAttribute.PropertyName, ToText(visibleWhenAttribute.Value)!);
    }

    private static SettingType ToSettingType(Type valueType)
    {
        if (valueType.IsEnum)
        {
            return SettingType.Choice;
        }

        return Type.GetTypeCode(valueType) switch
        {
            TypeCode.Boolean => SettingType.Boolean,
            TypeCode.Byte or TypeCode.SByte or TypeCode.Int16 or TypeCode.UInt16 or TypeCode.Int32 or TypeCode.UInt32 or TypeCode.Int64 or TypeCode.UInt64 => SettingType.WholeNumber,
            TypeCode.Single or TypeCode.Double or TypeCode.Decimal => SettingType.Number,
            _ => SettingType.Text,
        };
    }

    private static string? ToText(object? value)
    {
        return value switch
        {
            null => null,
            bool boolean => boolean ? "true" : "false",
            _ => Convert.ToString(value, CultureInfo.InvariantCulture),
        };
    }
}
