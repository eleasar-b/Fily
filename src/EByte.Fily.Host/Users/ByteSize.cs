using System.Globalization;
using System.Text.RegularExpressions;

namespace EByte.Fily.Host.Users;

/// <summary>
/// Reads sizes the way Kubernetes writes resource quantities: a number with an optional suffix,
/// <c>k</c>, <c>M</c>, <c>G</c>, <c>T</c>, <c>P</c> (powers of 1000) or <c>Ki</c>, <c>Mi</c>,
/// <c>Gi</c>, <c>Ti</c>, <c>Pi</c> (powers of 1024), such as <c>50Gi</c>, <c>1.5T</c> or <c>1000</c>.
/// </summary>
internal static partial class ByteSize
{
    /// <summary>Reads a size.</summary>
    /// <param name="text">The size, such as <c>50Gi</c>.</param>
    /// <param name="bytes">The size in bytes, rounded to a whole byte.</param>
    /// <returns>Whether <paramref name="text"/> is a size that fits a <see cref="long"/>.</returns>
    public static bool TryParse(string text, out long bytes)
    {
        bytes = 0;
        var match = Pattern().Match(text);
        if (!match.Success || !decimal.TryParse(match.Groups["number"].Value, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var number))
        {
            return false;
        }

        var suffix = match.Groups["suffix"].Value;
        var factor = 1m;
        if (suffix.Length > 0)
        {
            var power = "kMGTP".IndexOf(suffix[0] == 'K' ? 'k' : suffix[0], StringComparison.Ordinal) + 1;
            var multiplier = suffix.EndsWith('i') ? 1024m : 1000m;
            for (var i = 0; i < power; i++)
            {
                factor *= multiplier;
            }
        }

        if (number > long.MaxValue / factor)
        {
            return false;
        }

        var exact = Math.Round(number * factor);
        if (exact > long.MaxValue)
        {
            return false;
        }

        bytes = (long)exact;
        return true;
    }

    // Kubernetes writes "k" for 1000 and "Ki" for 1024.
    [GeneratedRegex(@"^\s*(?<number>\d+(\.\d+)?)\s*(?<suffix>k|M|G|T|P|Ki|Mi|Gi|Ti|Pi)?\s*$")]
    private static partial Regex Pattern();
}
