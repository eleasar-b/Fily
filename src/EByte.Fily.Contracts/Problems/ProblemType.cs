using System.Text.RegularExpressions;

namespace EByte.Fily.Contracts.Problems;

/// <summary>
/// One kind of expected error, such as "the name is taken". The host and every plug-in declare theirs once, as
/// static fields, and throw them with a <see cref="ProblemException"/>. Clients act on the code and translate it.
/// </summary>
public sealed partial class ProblemType
{
    /// <summary>Declares a kind of error.</summary>
    /// <param name="code">
    /// The stable code, <c>owner.reason</c> in kebab case, such as <c>files.name-taken</c>. The owner is the
    /// plug-in's key; <c>fily</c> belongs to the host. A published code never changes its meaning.
    /// </param>
    /// <param name="status">The HTTP status code, 400 to 599.</param>
    /// <param name="detail">
    /// The English sentence people read when no translation exists. <c>{name}</c> stands for the value of the
    /// <see cref="ProblemParameter"/> with that name. No ids and no names from the code.
    /// </param>
    /// <exception cref="ArgumentException">The code or the status is malformed.</exception>
    public ProblemType(string code, int status, string detail)
    {
        if (!CodePattern().IsMatch(code))
        {
            throw new ArgumentException($"'{code}' is not a problem code; write it like files.name-taken.", nameof(code));
        }

        ArgumentOutOfRangeException.ThrowIfLessThan(status, 400);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(status, 599);
        Code = code;
        Status = status;
        Detail = detail;
    }

    /// <summary>Gets the stable code.</summary>
    public string Code { get; }

    /// <summary>Gets the HTTP status code.</summary>
    public int Status { get; }

    /// <summary>Gets the English sentence with its placeholders.</summary>
    public string Detail { get; }

    /// <summary>Fills the placeholders of the English sentence.</summary>
    /// <param name="problemParameters">The values; a placeholder without one stays as it is.</param>
    /// <returns>The sentence.</returns>
    public string Describe(IReadOnlyList<ProblemParameter> problemParameters)
    {
        // One pass over the sentence, so a value that looks like a placeholder is not filled in turn.
        return PlaceholderPattern().Replace(Detail, m => problemParameters.FirstOrDefault(p => p.Name == m.Groups[1].Value)?.ToString() ?? m.Value);
    }

    [GeneratedRegex(@"^[a-z0-9]+(-[a-z0-9]+)*\.[a-z0-9]+(-[a-z0-9]+)*\z")]
    private static partial Regex CodePattern();

    [GeneratedRegex(@"\{(\w+)\}")]
    private static partial Regex PlaceholderPattern();
}
