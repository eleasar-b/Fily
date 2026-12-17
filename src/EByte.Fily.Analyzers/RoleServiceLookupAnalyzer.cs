using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace EByte.Fily.Analyzers;

/// <summary>
/// Reports a role service fetched from a service provider (<c>GetService</c>, <c>GetRequiredService</c>,
/// <c>GetServices</c> and their keyed forms). Fily reads what a plug-in needs from its constructors
/// without loading it, so a role service taken any other way stays unseen: the plug-in could start
/// without a provider for it, and the plug-ins page would not show the need.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class RoleServiceLookupAnalyzer : DiagnosticAnalyzer
{
    /// <summary>The diagnostic id.</summary>
    public const string DiagnosticId = "FILY0001";

    private const string FilyRoleAttributeName = "EByte.Fily.Contracts.Roles.FilyRoleAttribute";

    private static readonly ImmutableHashSet<string> _lookupMethods = ImmutableHashSet.Create(
        "GetService", "GetRequiredService", "GetServices", "GetKeyedService", "GetRequiredKeyedService", "GetKeyedServices");

    private static readonly DiagnosticDescriptor _rule = new DiagnosticDescriptor(
        DiagnosticId,
        "Inject role services in the constructor",
        "'{0}' is the role {1}: take it as a constructor parameter instead of fetching it from a service provider, so Fily sees that this plug-in needs it",
        "Usage",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => ImmutableArray.Create(_rule);

    /// <inheritdoc />
    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterOperationAction(AnalyzeInvocation, OperationKind.Invocation);
    }

    private static void AnalyzeInvocation(OperationAnalysisContext context)
    {
        var invocation = (IInvocationOperation)context.Operation;
        var method = invocation.TargetMethod;
        if (!_lookupMethods.Contains(method.Name) || !IsServiceProviderMethod(method))
        {
            return;
        }

        var serviceType = method.TypeArguments.Length == 1 ? method.TypeArguments[0] : TypeOfArgument(invocation);
        var roleAttribute = serviceType?.GetAttributes().FirstOrDefault(a => a.AttributeClass?.ToDisplayString() == FilyRoleAttributeName);
        if (serviceType is null || roleAttribute is null)
        {
            return;
        }

        var roleKey = roleAttribute.ConstructorArguments.Length > 0 ? roleAttribute.ConstructorArguments[0].Value as string : null;
        context.ReportDiagnostic(Diagnostic.Create(_rule, invocation.Syntax.GetLocation(), serviceType.Name, roleKey ?? "?"));
    }

    // IServiceProvider.GetService itself, or an extension method on a service provider.
    private static bool IsServiceProviderMethod(IMethodSymbol method)
    {
        var receiverType = method.IsExtensionMethod ? (method.ReducedFrom ?? method).Parameters.FirstOrDefault()?.Type : method.ContainingType;
        return receiverType is not null
            && (IsServiceProvider(receiverType) || receiverType.AllInterfaces.Any(IsServiceProvider));
    }

    private static bool IsServiceProvider(ITypeSymbol typeSymbol)
    {
        return typeSymbol.ToDisplayString() is "System.IServiceProvider" or "Microsoft.Extensions.DependencyInjection.IKeyedServiceProvider";
    }

    private static ITypeSymbol? TypeOfArgument(IInvocationOperation invocation)
    {
        return invocation.Arguments.Select(a => a.Value).OfType<ITypeOfOperation>().FirstOrDefault()?.TypeOperand;
    }
}
