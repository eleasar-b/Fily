namespace EByte.Fily.Contracts.Problems;

/// <summary>
/// An expected error that the client is told about. Throw it anywhere while a request runs, in the host or in a
/// plug-in: the host answers with Problem Details (RFC 9457) that carry the code. Any other exception is a bug
/// and answers 500 without details.
/// </summary>
/// <remarks>Sealed, so the host only ever handles a type of its own and not one of a plug-in that may unload.</remarks>
public sealed class ProblemException : Exception
{
    /// <summary>Creates an expected error.</summary>
    /// <param name="problemType">What went wrong.</param>
    /// <param name="parameters">The values of the sentence's placeholders.</param>
    public ProblemException(ProblemType problemType, params ProblemParameter[] parameters)
        : base(problemType.Describe(parameters))
    {
        Type = problemType;
        Parameters = parameters;
        FieldProblems = [];
    }

    /// <summary>Creates an error about the values of a request: 400 with <see cref="FilyProblems.InvalidInput"/>.</summary>
    /// <param name="fieldProblems">What is wrong with which field.</param>
    public ProblemException(params FieldProblem[] fieldProblems)
        : base(FilyProblems.InvalidInput.Detail)
    {
        Type = FilyProblems.InvalidInput;
        Parameters = [];
        FieldProblems = fieldProblems;
    }

    /// <summary>Gets what went wrong.</summary>
    public ProblemType Type { get; }

    /// <summary>Gets the values of the sentence's placeholders.</summary>
    public IReadOnlyList<ProblemParameter> Parameters { get; }

    /// <summary>Gets what is wrong with which field; empty if the error is not about the request's values.</summary>
    public IReadOnlyList<FieldProblem> FieldProblems { get; }
}
