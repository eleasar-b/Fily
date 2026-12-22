using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace EByte.Fily.Analyzers;

/// <summary>
/// Reports Minimal API endpoints: every <c>Map*</c> method of ASP.NET Core's
/// <c>EndpointRouteBuilderExtensions</c> (<c>MapGet</c>, <c>MapPost</c>, <c>MapGroup</c>, <c>Map</c> and the
/// like). Fily's HTTP endpoints are controller actions.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class MinimalApiAnalyzer : DiagnosticAnalyzer
{
    /// <summary>The diagnostic id.</summary>
    public const string DiagnosticId = "FILY0002";

    private const string EndpointRouteBuilderExtensionsName = "Microsoft.AspNetCore.Builder.EndpointRouteBuilderExtensions";

    private static readonly DiagnosticDescriptor _rule = new DiagnosticDescriptor(
        DiagnosticId,
        "Use a controller instead of a Minimal API",
        "'{0}' maps a Minimal API endpoint: write a controller action instead",
        "Design",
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
        if (invocation.TargetMethod.ContainingType?.ToDisplayString() == EndpointRouteBuilderExtensionsName)
        {
            context.ReportDiagnostic(Diagnostic.Create(_rule, invocation.Syntax.GetLocation(), invocation.TargetMethod.Name));
        }
    }
}
