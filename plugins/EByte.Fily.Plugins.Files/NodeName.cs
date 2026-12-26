using EByte.Fily.Contracts.Problems;

namespace EByte.Fily.Plugins.Files;

/// <summary>Rules for the names of folders and files.</summary>
internal static class NodeName
{
    /// <summary>The longest name allowed, in UTF-16 code units.</summary>
    public const int MaxLength = 255;

    /// <summary>How many numbered names to try before giving up on a free one.</summary>
    public const int MaxAttempts = 1000;

    /// <summary>Checks that <paramref name="name"/> can name a folder or file.</summary>
    /// <param name="name">The name to check.</param>
    /// <param name="field">The field of the request that holds the name.</param>
    /// <exception cref="ProblemException">The name is not allowed.</exception>
    public static void Validate(string? name, string field)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ProblemException(new FieldProblem(field, FilesProblems.NameMissing));
        }

        if (name.Length > MaxLength)
        {
            throw new ProblemException(new FieldProblem(field, FilesProblems.NameTooLong, new ProblemParameter("max", MaxLength)));
        }

        if (name is "." or ".." || name != name.Trim())
        {
            throw new ProblemException(new FieldProblem(field, FilesProblems.NameNotAllowed));
        }

        if (name.Any(c => c is '/' or '\\' || char.IsControl(c)))
        {
            throw new ProblemException(new FieldProblem(field, FilesProblems.NameCharacters));
        }
    }

    /// <summary>
    /// Returns the <paramref name="number"/>-th alternative of a taken name: <c>report (2).pdf</c>. The part before
    /// the extension is shortened where needed, so the alternative is never longer than <see cref="MaxLength"/>.
    /// </summary>
    /// <param name="name">The taken name.</param>
    /// <param name="number">The number to add, 2 or more.</param>
    /// <returns>The alternative name.</returns>
    public static string WithNumber(string name, int number)
    {
        var extension = Path.GetExtension(name);
        var stem = extension.Length == name.Length ? name : name[..^extension.Length];
        var suffix = $" ({number})";
        if (stem.Length == 0 || suffix.Length + extension.Length >= MaxLength)
        {
            (stem, extension) = (name, string.Empty);
        }

        var room = MaxLength - suffix.Length - extension.Length;
        if (stem.Length > room)
        {
            // Never cut a surrogate pair in half.
            stem = stem[..(char.IsHighSurrogate(stem[room - 1]) ? room - 1 : room)];
        }

        return $"{stem}{suffix}{extension}";
    }
}
