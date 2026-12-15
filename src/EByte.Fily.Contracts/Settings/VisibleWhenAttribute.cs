namespace EByte.Fily.Contracts.Settings;

/// <summary>
/// Shows a setting on the settings page only while another setting of the same class has a value,
/// such as the user name only while "Server requires sign-in" is on:
/// <c>[VisibleWhen(nameof(RequiresSignIn), true)]</c>. A hidden setting keeps its saved value.
/// </summary>
[AttributeUsage(AttributeTargets.Property, Inherited = false)]
public sealed class VisibleWhenAttribute : Attribute
{
    /// <summary>Creates the attribute.</summary>
    /// <param name="propertyName">The property of the other setting, best given with <c>nameof</c>.</param>
    /// <param name="value">The value it must have, such as <see langword="true"/> or an enum member.</param>
    public VisibleWhenAttribute(string propertyName, object value)
    {
        PropertyName = propertyName;
        Value = value;
    }

    /// <summary>Gets the property of the other setting.</summary>
    public string PropertyName { get; }

    /// <summary>Gets the value it must have.</summary>
    public object Value { get; }
}
