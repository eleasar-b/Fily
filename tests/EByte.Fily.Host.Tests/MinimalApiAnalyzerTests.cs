using System.Collections.Immutable;
using EByte.Fily.Analyzers;
using Microsoft.AspNetCore.Builder;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Xunit;

namespace EByte.Fily.Host.Tests;

/// <summary>The analyzer that keeps Minimal API endpoints out of Fily.</summary>
public sealed class MinimalApiAnalyzerTests
{
    /// <summary>Minimal API mappings are reported; other endpoint mappings are not.</summary>
    [Fact]
    public async Task ReportsMinimalApiEndpoints()
    {
        const string Source = """
            using Microsoft.AspNetCore.Builder;
            using Microsoft.AspNetCore.Routing;

            public static class Usage
            {
                public static void Map(IEndpointRouteBuilder endpoints)
                {
                    endpoints.MapGet("/a", () => "a");
                    endpoints.MapGroup("/b").MapPost("/c", () => "c");
                    endpoints.Map("/d", () => "d");
                    endpoints.MapFallbackToFile("index.html");
                    endpoints.MapControllers();
                }
            }
            """;

        var diagnostics = await AnalyzeAsync(Source);

        Assert.All(diagnostics, d => Assert.Equal(MinimalApiAnalyzer.DiagnosticId, d.Id));
        // Zero-based lines: MapGet, MapGroup and MapPost, Map; not the fallback file or the controllers.
        Assert.Equal([7, 8, 8, 9], diagnostics.Select(d => d.Location.GetLineSpan().StartLinePosition.Line).Order());
    }

    private static async Task<ImmutableArray<Diagnostic>> AnalyzeAsync(string source)
    {
        // The shared framework plus ASP.NET Core, as a web project sees them.
        var aspNetCoreDirectory = Path.GetDirectoryName(typeof(WebApplication).Assembly.Location)!;
        var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
            .Concat(Directory.GetFiles(aspNetCoreDirectory, "Microsoft.AspNetCore*.dll"))
            .Distinct(StringComparer.Ordinal)
            .Select(path => MetadataReference.CreateFromFile(path));
        var compilation = CSharpCompilation.Create(
            "Snippet",
            [CSharpSyntaxTree.ParseText(source)],
            references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        var compileErrors = compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ToList();
        Assert.Empty(compileErrors);
        return await compilation.WithAnalyzers([new MinimalApiAnalyzer()]).GetAnalyzerDiagnosticsAsync();
    }
}
