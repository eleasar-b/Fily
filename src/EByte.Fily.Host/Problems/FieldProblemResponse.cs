using System.Text.Json.Serialization;

namespace EByte.Fily.Host.Problems;

/// <summary>What is wrong with one field, in the <c>errors</c> of a problem response.</summary>
/// <param name="Field">The field as the client sent it; left out for the request as a whole.</param>
/// <param name="Code">The stable code.</param>
/// <param name="Detail">The English sentence.</param>
/// <param name="Params">The values in the sentence; left out if there are none.</param>
internal sealed record FieldProblemResponse(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Field,
    string Code,
    string Detail,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyDictionary<string, object>? Params);
