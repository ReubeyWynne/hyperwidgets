using Hyper.Generators;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Hyper.Tests;

/// <summary>Checks generator diagnostics against source files an application author would write.</summary>
public sealed class ConsumerDiagnosticTests
{
    private static readonly CSharpParseOptions Parse = new(LanguageVersion.Latest);

    [Fact]
    public void BrowserLambdaErrorPointsToConsumerCallAndExplainsUnsupportedOperation()
    {
        var (diagnostic, path) = Run("BrowserLambda.cs", new ClientGenerator());

        AssertLocation(diagnostic, path, expectedLine: 11, expectedText: "Text(\"value\").Show(() => Math.Round(Value.Value, 2) > 0)");
        Assert.Equal("HW0002", diagnostic.Id);
        Assert.Equal(DiagnosticSeverity.Error, diagnostic.Severity);
        Assert.Contains("Math.Round", diagnostic.GetMessage());
        Assert.Contains("midpoint rules differ", diagnostic.GetMessage());
    }

    [Fact]
    public void TemplateFallbackPointsToConsumerTypeAndExplainsHowToCompileIt()
    {
        var (diagnostic, path) = Run("TemplateFallback.cs", new TemplateGenerator());

        AssertLocation(diagnostic, path, expectedLine: 6, expectedText: "TemplateFallback");
        Assert.Equal("HW0001", diagnostic.Id);
        Assert.Equal(DiagnosticSeverity.Info, diagnostic.Severity);
        Assert.Contains("TemplateFallback renders without a template", diagnostic.GetMessage());
        Assert.Contains("before the first if statement", diagnostic.GetMessage());
    }

    [Fact]
    public void RouteBindingErrorPointsToPatternAndSuggestsPropertyOrSpellingFix()
    {
        var (diagnostic, path) = Run("RouteBinding.cs", new RouteGenerator());

        AssertLocation(diagnostic, path, expectedLine: 6, expectedText: "\"GET /people/{PersonId}\"");
        Assert.Equal("HWR106", diagnostic.Id);
        Assert.Equal(DiagnosticSeverity.Error, diagnostic.Severity);
        Assert.Contains("{PersonId}", diagnostic.GetMessage());
        Assert.Contains("Add a positional property named PersonId", diagnostic.GetMessage());
        Assert.Contains("correct the placeholder spelling", diagnostic.GetMessage());
    }

    private static (Diagnostic Diagnostic, string Path) Run(string fileName, IIncrementalGenerator generator)
    {
        var path = Path.GetFullPath(Path.Combine(Repo.Root, "tests", "diagnostics", fileName));
        var source = File.ReadAllText(path);
        var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
            .Split(Path.PathSeparator)
            .Append(typeof(Widget).Assembly.Location)
            .Distinct()
            .Select(p => MetadataReference.CreateFromFile(p));
        var compilation = CSharpCompilation.Create(
            "ConsumerDiagnosticFixture",
            [CSharpSyntaxTree.ParseText(source, Parse, path)],
            references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));
        var result = CSharpGeneratorDriver.Create([generator.AsSourceGenerator()], parseOptions: Parse)
            .RunGenerators(compilation, TestContext.Current.CancellationToken)
            .GetRunResult();
        var diagnostic = Assert.Single(result.Diagnostics);
        return (diagnostic, path);
    }

    private static void AssertLocation(Diagnostic diagnostic, string path, int expectedLine, string expectedText)
    {
        Assert.Equal(path, diagnostic.Location.GetLineSpan().Path);
        Assert.Equal(expectedLine - 1, diagnostic.Location.GetLineSpan().StartLinePosition.Line);
        Assert.True(diagnostic.Location.SourceSpan.Length > 0);
        Assert.Equal(expectedText, diagnostic.Location.SourceTree!.GetText().ToString(diagnostic.Location.SourceSpan));
    }
}
