namespace EByte.Fily.Contracts;

/// <summary>
/// Tells Fily how to treat a plug-in, next to Splicer's <c>SplicerPlugin</c> attribute:
/// <c>[assembly: FilyPlugin(Stage = PluginStage.Infrastructure)]</c>. Fily reads it before it loads
/// the plug-in. A plug-in without it is a <see cref="PluginStage.Feature"/> plug-in.
/// </summary>
[AttributeUsage(AttributeTargets.Assembly)]
public sealed class FilyPluginAttribute : Attribute
{
    /// <summary>Gets when Fily loads the plug-in; default <see cref="PluginStage.Feature"/>.</summary>
    public PluginStage Stage { get; set; } = PluginStage.Feature;
}
