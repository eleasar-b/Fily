using System.ComponentModel.DataAnnotations;

namespace EByte.Fily.Host.Users;

/// <summary>Accepts an empty value or a size that <see cref="ByteSize"/> can read.</summary>
[AttributeUsage(AttributeTargets.Property)]
internal sealed class ByteSizeAttribute : ValidationAttribute
{
    /// <summary>Creates the attribute.</summary>
    public ByteSizeAttribute()
        : base("{0} must be a number with an optional unit: k, M, G, T, P (1000-based) or Ki, Mi, Gi, Ti, Pi (1024-based), such as 50Gi or 1.5T; or empty.")
    {
    }

    /// <inheritdoc />
    public override bool IsValid(object? value)
    {
        return value is null || value is string text && (string.IsNullOrWhiteSpace(text) || ByteSize.TryParse(text, out _));
    }
}
