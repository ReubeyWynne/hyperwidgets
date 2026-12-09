using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace Hyper.Generators;

/// <summary>Provides live page members in the IDE. Normal builds supply this source before RDG runs.</summary>
[Generator]
public sealed class PageDesignTimeGenerator : IIncrementalGenerator
{
    public void Initialize(IncrementalGeneratorInitializationContext context) =>
        context.RegisterSourceOutput(context.CompilationProvider, static (output, compilation) =>
        {
            if (compilation is not CSharpCompilation csharp ||
                csharp.Assembly.GetTypeByMetadataName("Hyper.Generated.GeneratedRoutes") is not null ||
                csharp.GetTypeByMetadataName("Hyper.PageRouteAttribute") is null)
                return;

            var pages = PageRoutes.Generate(csharp, output.ReportDiagnostic);
            var options = csharp.SyntaxTrees.FirstOrDefault()?.Options as CSharpParseOptions;
            var pageTree = CSharpSyntaxTree.ParseText(pages, options, cancellationToken: output.CancellationToken);
            var augmented = csharp.AddSyntaxTrees(pageTree);
            var semantic = augmented.GetSemanticModel(pageTree);
            var generatedRoutes = pageTree.GetRoot(output.CancellationToken).DescendantNodes()
                .OfType<RecordDeclarationSyntax>()
                .Where(record => record.AttributeLists.Count > 0)
                .Select(record => semantic.GetDeclaredSymbol(record, output.CancellationToken)?.ToDisplayString() + ".Route.g.cs")
                .ToHashSet(StringComparer.Ordinal);

            // Peer generators cannot see one another's output. Bind the synthetic records here and emit their
            // route members alongside the IDE map. RouteGenerator still supplies authored records separately.
            var run = CSharpGeneratorDriver.Create([new RouteGenerator(emitEndpoints: true).AsSourceGenerator()], parseOptions: options)
                .RunGenerators(augmented, output.CancellationToken).GetRunResult();
            foreach (var source in run.GeneratedTrees)
            {
                var hint = Path.GetFileName(source.FilePath);
                if (hint == "Hyper.GeneratedRoutes.g.cs" || generatedRoutes.Contains(hint))
                    output.AddSource(hint, source.GetText(output.CancellationToken));
            }

            if (pages.Length > 0)
                output.AddSource("Hyper.PageLifecycle.g.cs", SourceText.From("#nullable enable\n" + pages, Encoding.UTF8));
        });
}
