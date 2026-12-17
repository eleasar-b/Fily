using System.Collections.Immutable;
using EByte.Fily.Analyzers;
using EByte.Fily.Contracts.Roles;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Xunit;

namespace EByte.Fily.Host.Tests;

/// <summary>The analyzer that keeps plug-ins from fetching role services from a service provider.</summary>
public sealed class RoleServiceLookupAnalyzerTests
{
    /// <summary>Every way of fetching a role service is reported; other services and constructor parameters are not.</summary>
    [Fact]
    public async Task ReportsRoleServicesFetchedFromAServiceProvider()
    {
        const string Source = """
            using System;
            using System.Collections.Generic;
            using EByte.Fily.Contracts.Messaging;
            using EByte.Fily.Contracts.Search;
            using EByte.Fily.Contracts.Storage;
            using Microsoft.Extensions.DependencyInjection;

            public sealed class Usage(IBlobStore blobStore)
            {
                public IBlobStore BlobStore => blobStore;

                public void Fetch(IServiceProvider serviceProvider)
                {
                    serviceProvider.GetRequiredService<IEventBus>();
                    serviceProvider.GetService<IBlobStore>();
                    serviceProvider.GetServices<ISearchProvider>();
                    serviceProvider.GetService(typeof(IEventBus));
                    serviceProvider.GetRequiredKeyedService<IBlobStore>("key");
                    serviceProvider.GetRequiredService<IComparer<string>>();
                }
            }
            """;

        var diagnostics = await AnalyzeAsync(Source);

        Assert.All(diagnostics, d => Assert.Equal(RoleServiceLookupAnalyzer.DiagnosticId, d.Id));
        // Zero-based lines: the five role lookups, not the IComparer one below them.
        Assert.Equal([13, 14, 15, 16, 17], diagnostics.Select(d => d.Location.GetLineSpan().StartLinePosition.Line).Order());
        Assert.Contains("Fily.EventBus", diagnostics.OrderBy(d => d.Location.SourceSpan.Start).First().GetMessage(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal);
    }

    private static async Task<ImmutableArray<Diagnostic>> AnalyzeAsync(string source)
    {
        // The whole shared framework, as a real build sees it, plus Fily's contracts.
        var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
            .Select(path => MetadataReference.CreateFromFile(path))
            .Append(MetadataReference.CreateFromFile(typeof(FilyRoleAttribute).Assembly.Location));
        var compilation = CSharpCompilation.Create(
            "Snippet",
            [CSharpSyntaxTree.ParseText(source)],
            references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        var compileErrors = compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ToList();
        Assert.Empty(compileErrors);
        return await compilation.WithAnalyzers([new RoleServiceLookupAnalyzer()]).GetAnalyzerDiagnosticsAsync();
    }
}
