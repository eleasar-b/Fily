using System.Reflection;
using System.Runtime.CompilerServices;

namespace EByte.Fily.Contracts.Problems;

/// <summary>
/// Names the errors an action answers with, so the API documentation lists them:
/// <c>[ProducesProblems(typeof(FilesProblems), nameof(FilesProblems.NameTaken))]</c>. One attribute per class that
/// declares errors; on a controller it counts for all its actions. <see cref="FilyProblems.Always"/> needs no
/// attribute. The host logs a warning when an action answers with a code it does not name.
/// </summary>
/// <param name="problems">The class that declares the errors as public static <see cref="ProblemType"/> fields.</param>
/// <param name="names">The names of the fields.</param>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true)]
public sealed class ProducesProblemsAttribute(Type problems, params string[] names) : Attribute
{
    /// <summary>Gets the class that declares the errors.</summary>
    public Type Problems { get; } = problems;

    /// <summary>Gets the names of the fields.</summary>
    public IReadOnlyList<string> Names { get; } = names;

    /// <summary>Reads the named errors; a name without such a field is left out.</summary>
    /// <returns>The errors.</returns>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public IEnumerable<ProblemType> GetProblemTypes()
    {
        return Names.Select(n => Problems.GetField(n, BindingFlags.Public | BindingFlags.Static)?.GetValue(null)).OfType<ProblemType>();
    }
}
