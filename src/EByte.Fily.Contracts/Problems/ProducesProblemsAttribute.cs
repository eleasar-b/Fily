namespace EByte.Fily.Contracts.Problems;

/// <summary>
/// Names the class whose <see cref="ProblemType"/> fields a controller's actions may answer with, so the API
/// documentation lists them. The errors of <see cref="FilyProblems"/> are always listed.
/// </summary>
/// <param name="problems">The class that declares the errors as static fields, such as <c>FilesProblems</c>.</param>
[AttributeUsage(AttributeTargets.Class)]
public sealed class ProducesProblemsAttribute(Type problems) : Attribute
{
    /// <summary>Gets the class that declares the errors.</summary>
    public Type Problems { get; } = problems;
}
