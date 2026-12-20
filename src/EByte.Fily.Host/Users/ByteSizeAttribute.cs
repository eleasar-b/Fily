using System.ComponentModel.DataAnnotations;

namespace EByte.Fily.Host.Users;

/// <summary>Accepts an empty value or a size that <see cref="ByteSize"/> can read.</summary>
[AttributeUsage(AttributeTargets.Property)]
internal sealed class ByteSizeAttribute : ValidationAttribute
{
    /// <summary>Creates the attribute.</summary>
    public ByteSizeAttribute()
        : base("{0} must be a size such as 50Gi, 500G or 1.5Ti, or empty.")
    {
    }

    /// <inheritdoc />
    public override bool IsValid(object? value)
    {
        return value is null || value is string text && (string.IsNullOrWhiteSpace(text) || ByteSize.TryParse(text, out _));
    }
}
