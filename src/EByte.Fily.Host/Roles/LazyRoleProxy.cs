using System.Reflection;
using System.Runtime.ExceptionServices;

namespace EByte.Fily.Host.Roles;

/// <summary>
/// Stands in for an infrastructure role's service in the host's container, which plug-ins see: it
/// forwards every call to the plug-in bound to the role. Splicer copies host services into a plug-in's
/// container when the plug-in loads, which for infrastructure plug-ins is before the roles are bound,
/// so the real service cannot be handed out directly.
/// </summary>
// Not sealed: DispatchProxy derives the proxy type from it.
internal class LazyRoleProxy : DispatchProxy
{
    private Func<object>? _resolve;

    /// <summary>Creates a proxy.</summary>
    /// <typeparam name="TService">The role's interface.</typeparam>
    /// <param name="resolve">Returns the bound service; it throws until the roles are bound.</param>
    /// <returns>The proxy.</returns>
    public static TService Create<TService>(Func<TService> resolve)
        where TService : class
    {
        var proxy = Create<TService, LazyRoleProxy>();
        ((LazyRoleProxy)(object)proxy)._resolve = resolve;
        return proxy;
    }

    /// <inheritdoc />
    protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
    {
        ArgumentNullException.ThrowIfNull(targetMethod);
        try
        {
            return targetMethod.Invoke(_resolve!(), args);
        }
        catch (TargetInvocationException ex) when (ex.InnerException is not null)
        {
            ExceptionDispatchInfo.Throw(ex.InnerException);
            throw;
        }
    }
}
