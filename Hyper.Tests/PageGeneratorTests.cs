using Hyper.Generators;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Hyper.Tests;

public sealed class PageGeneratorTests
{
    private const string Source = """
        using System.Security.Claims;
        using System.Threading;
        using System.Threading.Tasks;
        using Hyper;
        using Microsoft.AspNetCore.Authorization;
        using Microsoft.AspNetCore.Http;
        using Microsoft.AspNetCore.RateLimiting;
        using static Hyper.Widgets;

        [PageRoute("/fixture/{ListId}", Group = "test")]
        [Authorize]
        [AllowAnonymous]
        [EnableRateLimiting("page-policy")]
        public sealed partial record TestPage(int ListId) : Page
        {
            public override string Title => "Fixture";
            protected override Widget Scaffold() =>
                Column(children: [Regions.Items.Mount(Text("Waiting")), Regions.Notes.Mount(Text("Waiting"))]);

            [Load("items")]
            public Task<Widget> Read(ClaimsPrincipal route, HttpContext page, CancellationToken ct) =>
                Task.FromResult(Text(ListId.ToString()));

            [Load("notes")]
            public Task<Widget> Notes(Reader reader) => Task.FromResult(Text(reader.Name));

            [Command("items", "POST /add/{itemId}")]
            [AllowAnonymous]
            public Patch Add(int itemId, HttpContext route) => Patch.Remove(itemId.ToString());
        }

        public sealed record Reader(string Name);
        """;

    private static (GeneratorDriverRunResult Result, Compilation Output) Run(string source)
    {
        var parse = new CSharpParseOptions(LanguageVersion.Latest);
        var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
            .Select(file => MetadataReference.CreateFromFile(file));
        var compilation = CSharpCompilation.Create("PageFixture", [CSharpSyntaxTree.ParseText(source, parse, path: "fixture.cs")],
            references, new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        var driver = CSharpGeneratorDriver.Create(
            [new PageDesignTimeGenerator().AsSourceGenerator(), new RouteGenerator().AsSourceGenerator()], parseOptions: parse)
            .RunGeneratorsAndUpdateCompilation(compilation, out var output, out _, TestContext.Current.CancellationToken);
        return (driver.GetRunResult(), output);
    }

    [Fact]
    public void DesignTimeRoutesProvidePageMembersAndBindOnlyServicesAsServices()
    {
        var (result, output) = Run(Source);
        Assert.Empty(result.Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error));
        Assert.Empty(output.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error));
        var generated = result.Results.SelectMany(r => r.GeneratedSources)
            .Single(s => s.HintName == "Hyper.GeneratedRoutes.g.cs").SourceText.ToString();
        Assert.Contains("MapGet(\"/fixture/{ListId}/_regions/items\"", generated);
        Assert.Contains("MapGet(\"/fixture/{ListId}/_regions/notes\"", generated);
        Assert.Contains("MapPost(\"/fixture/{ListId}/add/{itemId}\"", generated);
        Assert.Contains("EnableRateLimitingAttribute(\"page-policy\")", generated);
        Assert.Contains("AuthorizeAttribute", generated);
        Assert.Contains("global::System.Security.Claims.ClaimsPrincipal route", generated);
        Assert.DoesNotContain("FromServicesAttribute] global::System.Security.Claims.ClaimsPrincipal", generated);
        Assert.DoesNotContain("FromServicesAttribute] global::Microsoft.AspNetCore.Http.HttpContext", generated);
        Assert.Contains("FromServicesAttribute] global::Reader reader", generated);
        var lifecycle = result.Results.SelectMany(r => r.GeneratedSources)
            .Single(s => s.HintName == "Hyper.PageLifecycle.g.cs").SourceText.ToString();
        Assert.Contains("ConditionalWeakTable", lifecycle);
        Assert.Contains("PageEntry.Handle(new PageEntry(__route.@ListId)", lifecycle);
    }

    [Fact]
    public void DesignTimeRoutesAlsoMapProjectsWithOnlyAuthoredRoutes()
    {
        const string source = """
            using Hyper;
            using Hyper.Generated;
            using Microsoft.AspNetCore.Routing;
            [Route("GET /hello")]
            public sealed partial record Hello()
            {
                public static Patch Handle(Hello route) => Patch.None;
                public static void Setup(IEndpointRouteBuilder endpoints) => endpoints.MapRoutes();
            }
            """;
        var (result, output) = Run(source);
        Assert.Empty(result.Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error));
        Assert.Empty(output.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error));
    }

    [Theory]
    [InlineData("int itemId", "int? itemId")]
    [InlineData("public Patch Add", "public string Add")]
    [InlineData("public Patch Add", "public Patch RefreshItems")]
    [InlineData("    public override string Title", "    public string Route => \"\";\n    public override string Title")]
    public void InvalidPageSignaturesReportOnTheAuthoredSource(string before, string after)
    {
        var (result, _) = Run(Source.Replace(before, after, StringComparison.Ordinal));
        var diagnostic = Assert.Single(result.Diagnostics, d => d.Id == "HWP100");
        Assert.Equal("fixture.cs", diagnostic.Location.SourceTree?.FilePath);
    }
}
