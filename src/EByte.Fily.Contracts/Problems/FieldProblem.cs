namespace EByte.Fily.Contracts.Problems;

/// <summary>What is wrong with one value of a request, so a form can show it right below the field.</summary>
public sealed class FieldProblem
{
    /// <summary>Creates a problem of one field.</summary>
    /// <param name="field">
    /// The field as the client sent it: the JSON property, the query parameter or the settings key;
    /// <see langword="null"/> if it is about the request as a whole.
    /// </param>
    /// <param name="problemType">What is wrong. Its status is not used: field problems always answer 400.</param>
    /// <param name="parameters">The values of the sentence's placeholders.</param>
    public FieldProblem(string? field, ProblemType problemType, params ProblemParameter[] parameters)
    {
        Field = field;
        Type = problemType;
        Parameters = parameters;
    }

    /// <summary>Gets the field; <see langword="null"/> for the request as a whole.</summary>
    public string? Field { get; }

    /// <summary>Gets what is wrong.</summary>
    public ProblemType Type { get; }

    /// <summary>Gets the values of the sentence's placeholders.</summary>
    public IReadOnlyList<ProblemParameter> Parameters { get; }
}
