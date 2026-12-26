using System.Globalization;

namespace EByte.Fily.Contracts.Problems;

/// <summary>
/// A value in the sentence of a <see cref="ProblemType"/>, such as the name that is taken. Only plain values:
/// the client formats them for its language, and the host never serializes a plug-in's own type, which would
/// keep the plug-in from unloading.
/// </summary>
public sealed class ProblemParameter
{
    /// <summary>Creates a text value.</summary>
    /// <param name="name">The placeholder's name.</param>
    /// <param name="value">The value.</param>
    public ProblemParameter(string name, string value)
        : this(name, (object)value)
    {
    }

    /// <summary>Creates a number.</summary>
    /// <param name="name">The placeholder's name.</param>
    /// <param name="value">The value.</param>
    public ProblemParameter(string name, long value)
        : this(name, (object)value)
    {
    }

    /// <summary>Creates a point in time.</summary>
    /// <param name="name">The placeholder's name.</param>
    /// <param name="value">The value.</param>
    public ProblemParameter(string name, DateTimeOffset value)
        : this(name, (object)value)
    {
    }

    private ProblemParameter(string name, object value)
    {
        Name = name;
        Value = value;
    }

    /// <summary>Gets the placeholder's name.</summary>
    public string Name { get; }

    /// <summary>Gets the value: a <see cref="string"/>, a <see cref="long"/> or a <see cref="DateTimeOffset"/>.</summary>
    public object Value { get; }

    /// <summary>Returns the value as the English sentence shows it.</summary>
    /// <returns>The value's text.</returns>
    public override string ToString()
    {
        return Value is DateTimeOffset dateTimeOffset
            ? dateTimeOffset.ToString("yyyy-MM-dd HH:mm zzz", CultureInfo.InvariantCulture)
            : Convert.ToString(Value, CultureInfo.InvariantCulture) ?? string.Empty;
    }
}
