using System.Collections.Immutable;
using Hyper.Generators;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Hyper.Tests;

/// <summary>Checks that HW0004 flags raw script code that isn't a constant and leaves safe calls alone.</summary>
public sealed class RawScriptAnalyzerTests
{
    private const string Header = """
        using Hyper;
        using static Hyper.Widgets;

        public class Sample
        {
            public static string Name = "x";
            public static int Count = 1;
            public static void Run()
            {

        """;

    private static readonly MetadataReference[] References =
        ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
            .Split(Path.PathSeparator)
            .Append(typeof(Widget).Assembly.Location)
            .Distinct()
            .Select(p => (MetadataReference)MetadataReference.CreateFromFile(p))
            .ToArray();

    private static async Task<ImmutableArray<Diagnostic>> Analyse(string body)
    {
        var tree = CSharpSyntaxTree.ParseText(Header + body + "\n    }\n}\n", new CSharpParseOptions(LanguageVersion.Latest));
        var compilation = CSharpCompilation.Create(
            "RawScriptSample",
            [tree],
            References,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));
        var withAnalyzer = compilation.WithAnalyzers([new RawScriptAnalyzer()]);
        var all = await withAnalyzer.GetAnalyzerDiagnosticsAsync();
        return all;
    }

    [Theory]
    [InlineData("""Js($"$name = '{Name}'");""", "Widgets.Js")]
    [InlineData("""Js("$count = " + Count);""", "Widgets.Js")]
    [InlineData("""Js(Name);""", "Widgets.Js")]
    [InlineData("""Patch.Script($"location.href = '{Name}'");""", "Patch.Script")]
    [InlineData("""Patch.Script(Name);""", "Patch.Script")]
    public async Task Warns_for_code_that_changes_at_run_time(string call, string method)
    {
        var diagnostics = await Analyse(call);
        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal("HW0004", diagnostic.Id);
        Assert.Equal(DiagnosticSeverity.Warning, diagnostic.Severity);
        Assert.Contains(method, diagnostic.GetMessage());
    }

    [Theory]
    [InlineData("""Js("hyperTheme.cycle()");""")]
    [InlineData("""Js("$a = " + "1");""")]
    [InlineData("""const string Code = "void 0"; Js($"{Code}");""")]
    [InlineData("""Js(() => Count);""")]
    [InlineData("""Patch.Script("document.title = 'Done'");""")]
    public async Task Stays_quiet_for_constants_and_lambdas(string call)
    {
        Assert.Empty(await Analyse(call));
    }
}
