using System.Reflection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;

namespace EByte.Fily.Host.Hosting;

/// <summary>
/// Finds the host's own controllers although they are <c>internal</c>; MVC's default only takes public
/// classes, and the host's controllers return internal types.
/// </summary>
internal sealed class HostControllerFeatureProvider : ControllerFeatureProvider
{
    /// <summary>Tells whether a type is a controller of the host assembly.</summary>
    /// <param name="typeInfo">The type to check.</param>
    /// <returns><see langword="true"/> for a concrete <see cref="ControllerBase"/> of the host.</returns>
    protected override bool IsController(TypeInfo typeInfo)
    {
        return typeInfo.Assembly == typeof(HostControllerFeatureProvider).Assembly
            && typeInfo.IsClass
            && !typeInfo.IsAbstract
            && !typeInfo.ContainsGenericParameters
            && typeof(ControllerBase).IsAssignableFrom(typeInfo);
    }
}
