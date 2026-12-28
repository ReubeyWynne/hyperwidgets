using Hyper.Generators;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Hyper.Tests;

/// <summary>
/// Runs the template generator over the benchmark scenarios and compares each generated file with a stored copy
/// in <c>Snapshots</c>. Set <c>UPDATE_SNAPSHOTS=1</c> to rewrite the stored copies after an intended change.
/// </summary>
public sealed class GeneratorSnapshotTests
{
    private static readonly Lazy<GeneratorRunResult> Run = new(RunGenerator);

    public static TheoryData<string> GeneratedFiles() =>
        new(Run.Value.GeneratedSources.Select(s => s.HintName).Order());

    [Theory]
    [MemberData(nameof(GeneratedFiles))]
    public void GeneratedCodeMatchesSnapshot(string hintName)
    {
        var actual = Run.Value.GeneratedSources.Single(s => s.HintName == hintName).SourceText.ToString().ReplaceLineEndings("\n");
        var path = Path.Combine(Repo.Root, "Hyper.Tests", "Snapshots", hintName);

        if (Environment.GetEnvironmentVariable("UPDATE_SNAPSHOTS") == "1" || !File.Exists(path))
        {
            File.WriteAllText(path, actual);
            if (Environment.GetEnvironmentVariable("UPDATE_SNAPSHOTS") != "1")
                Assert.Fail($"Wrote a new snapshot at {path}. Check it and commit it.");
            return;
        }

        Assert.Equal(File.ReadAllText(path).ReplaceLineEndings("\n"), actual);
    }

    [Fact]
    public void GeneratesOneTemplatePerCompilableComponent()
    {
        var names = Run.Value.GeneratedSources.Select(s => s.HintName).Order().ToArray();
        Assert.Equal(
            ["AppShell.Template.g.cs", "ChainPage.Template.g.cs", "ChainRow.Template.g.cs", "LambdaListPage.Template.g.cs", "LambdaPage.Template.g.cs", "LambdaRow.Template.g.cs", "OwnerPage.Template.g.cs", "SmallPage.Template.g.cs", "StatusPage.Template.g.cs", "StatusRow.Template.g.cs",
             "TablePage.Template.g.cs", "TableRow.Template.g.cs", "TickPage.Template.g.cs", "TodoRow.Template.g.cs"],
            names);
    }

    [Fact]
    public void ReportsComponentsThatCantBeCompiled()
    {
        var source = """
            namespace Sample;

            public sealed partial record Loop(int Depth) : Component
            {
                protected override Widget Build()
                {
                    Widget w = Text("Bottom");
                    for (var i = 0; i < Depth; i++) w = Padding(EdgeInsets.All(1), w);
                    return w;
                }
            }
            """;
        var result = RunGenerator(source);

        Assert.Empty(result.GeneratedSources);
        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal("HW0001", diagnostic.Id);
        Assert.Contains("Loop", diagnostic.GetMessage());
    }

    [Fact]
    public void ReportsLocalsAfterAnIfStatement()
    {
        var source = """
            namespace Sample;

            public sealed partial record Late(string? Name) : Component
            {
                protected override Widget Build()
                {
                    if (Name is null) return Text("Nobody");
                    var greeting = $"Hello, {Name}";
                    return Text(greeting);
                }
            }
            """;
        var result = RunGenerator(source);

        Assert.Empty(result.GeneratedSources);
        if (result.Exception is { } ex) Assert.Fail(ex.ToString());
        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Contains("before the first if statement", diagnostic.GetMessage());
    }

    [Fact]
    public void GeneratedCodeCompiles()
    {
        var compilation = Compile(File.ReadAllText(Path.Combine(Repo.Root, "Benchmarks", "Scenarios.cs")));
        Driver()
            .RunGeneratorsAndUpdateCompilation(compilation, out var output, out _, TestContext.Current.CancellationToken);

        var errors = output.GetDiagnostics(TestContext.Current.CancellationToken).Where(d => d.Severity == DiagnosticSeverity.Error).ToArray();
        Assert.Empty(errors);
    }

    [Theory]
    [InlineData("Math.Round(Value.Value, 2) > 0")]
    [InlineData("Name.Value.Contains(\"abc\", StringComparison.OrdinalIgnoreCase)")]
    [InlineData("(int)Value.Value > 0")]
    public void ClientGeneratorRejectsOperationsWithDifferentSemantics(string expression)
    {
        var compilation = Compile($$"""
            public partial class Example
            {
                private static readonly Signal<double> Value = new("value");
                private static readonly Signal<string> Name = new("name");
                public Widget Build() => Text("example").Show(() => {{expression}});
            }
            """);
        var result = CSharpGeneratorDriver
            .Create([new ClientGenerator().AsSourceGenerator()], parseOptions: Parse)
            .RunGenerators(compilation, TestContext.Current.CancellationToken)
            .GetRunResult();

        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.Id == "HW0002");
    }

    [Theory]
    [InlineData("(Big.Value & 1) != 0")]
    [InlineData("(Unsigned.Value | 1u) != 0")]
    [InlineData("(Big.Value << 1) != 0")]
    public void ClientGeneratorRejectsBitwiseOperatorsOnAnythingButInt(string expression)
    {
        var compilation = Compile($$"""
            public partial class Example
            {
                private static readonly Signal<long> Big = new("big");
                private static readonly Signal<uint> Unsigned = new("unsigned");
                public Widget Build() => Text("example").Show(() => {{expression}});
            }
            """);
        var result = CSharpGeneratorDriver
            .Create([new ClientGenerator().AsSourceGenerator()], parseOptions: Parse)
            .RunGenerators(compilation, TestContext.Current.CancellationToken)
            .GetRunResult();

        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.Id == "HW0002" && diagnostic.GetMessage().Contains("bitwise"));
    }

    [Fact]
    public void ClientGeneratorAcceptsAWideningCast()
    {
        var compilation = Compile("""
            public partial class Example
            {
                private static readonly Signal<int> Count = new("count");
                public Widget Build() => Text("example").Show(() => (double)Count.Value / 2 > 1);
            }
            """);
        var result = CSharpGeneratorDriver
            .Create([new ClientGenerator().AsSourceGenerator()], parseOptions: Parse)
            .RunGenerators(compilation, TestContext.Current.CancellationToken)
            .GetRunResult();

        Assert.DoesNotContain(result.Diagnostics, diagnostic => diagnostic.Id == "HW0002");
    }

    private static GeneratorRunResult RunGenerator() =>
        RunGenerator(File.ReadAllText(Path.Combine(Repo.Root, "Benchmarks", "Scenarios.cs")));

    private static GeneratorRunResult RunGenerator(string source) =>
        Driver()
            .RunGenerators(Compile(source), TestContext.Current.CancellationToken)
            .GetRunResult()
            .Results.Single();

    private static readonly CSharpParseOptions Parse = new(LanguageVersion.Latest);

    private static GeneratorDriver Driver() =>
        CSharpGeneratorDriver.Create([new TemplateGenerator().AsSourceGenerator()], parseOptions: Parse);

    private static CSharpCompilation Compile(string source)
    {
        const string usings = "global using System; global using System.Linq; global using Hyper; global using static Hyper.Widgets; global using Hyper.UI; global using static Hyper.UI.Kit;";
        var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
            .Split(Path.PathSeparator)
            .Append(typeof(Widget).Assembly.Location)
            .Append(typeof(Hyper.UI.Kit).Assembly.Location)
            .Distinct()
            .Select(p => MetadataReference.CreateFromFile(p));
        return CSharpCompilation.Create(
            "Snapshots",
            [CSharpSyntaxTree.ParseText(usings, Parse), CSharpSyntaxTree.ParseText(source, Parse)],
            references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));
    }
}
