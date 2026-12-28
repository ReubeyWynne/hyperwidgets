using System.Globalization;
using System.Net;
using System.Reflection;
using Hyper.Generators;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Hyper.Tests;

/// <summary>
/// Runs the route generator over small sources. Each diagnostic has its own test, the generated code of representative
/// routes is compared with stored snapshots, and the generated routes are compiled and exercised behind Kestrel.
/// </summary>
public sealed class RouteGeneratorTests
{
    private const string Header = """
        using System;
        using System.Collections.Generic;
        using System.Threading;
        using Hyper;
        using Microsoft.AspNetCore.Http;
        using System.Threading.Tasks;

        """;

    private static readonly CSharpParseOptions Parse = new(LanguageVersion.Latest);

    private static readonly MetadataReference[] References =
        ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
            .Split(Path.PathSeparator)
            .Append(typeof(Widget).Assembly.Location)
            .Distinct()
            .Select(p => (MetadataReference)MetadataReference.CreateFromFile(p))
            .ToArray();

    private static int assemblies;

    private static CSharpCompilation Compile(string source) =>
        CSharpCompilation.Create(
            "RouteSamples" + Interlocked.Increment(ref assemblies),
            [CSharpSyntaxTree.ParseText(Header + source, Parse)],
            References,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));

    private static (GeneratorDriverRunResult Result, Compilation Output) Run(string source, bool emitEndpoints = false)
    {
        var generator = emitEndpoints ? new RouteGenerator(emitEndpoints: true) : new RouteGenerator();
        var driver = CSharpGeneratorDriver.Create([generator.AsSourceGenerator()], parseOptions: Parse)
            .RunGeneratorsAndUpdateCompilation(Compile(source), out var output, out _, TestContext.Current.CancellationToken);
        return (driver.GetRunResult(), output);
    }

    private static string[] Codes(string source) =>
        Run(source).Result.Diagnostics.Where(d => d.Id.StartsWith("HWR", StringComparison.Ordinal)).Select(d => d.Id).Order().ToArray();

    private static string[] Errors(Compilation output) =>
        output.GetDiagnostics(TestContext.Current.CancellationToken)
            .Where(d => d.Severity == DiagnosticSeverity.Error)
            .Select(d => d.ToString())
            .ToArray();

    // ---- Diagnostics ----

    [Fact]
    public void Hwr100_RouteRecordMustBePartial() =>
        Assert.Equal(["HWR100"], Codes("""
            [Route("GET /x")]
            record R { public static IResult Handle(R r) => Results.Ok(); }
            """));

    [Fact]
    public void Hwr100_ContainingTypesMustBePartial() =>
        Assert.Equal(["HWR100"], Codes("""
            class Outer
            {
                [Route("GET /x")]
                internal partial record R { public static IResult Handle(R r) => Results.Ok(); }
            }
            """));

    [Fact]
    public void Hwr101_HandleIsRequiredUnlessExternal() =>
        Assert.Equal(["HWR101"], Codes("""
            [Route("GET /x")]
            partial record R;
            """));

    [Fact]
    public void Hwr102_ExternalRouteHasNoHandle() =>
        Assert.Equal(["HWR102"], Codes("""
            [Route("GET /x", External = true)]
            partial record R { public static IResult Handle(R r) => Results.Ok(); }
            """));

    [Fact]
    public void Hwr103_OnlyOneHandle() =>
        Assert.Equal(["HWR103"], Codes("""
            [Route("GET /x")]
            partial record R
            {
                public static IResult Handle(R r) => Results.Ok();
                public static IResult Handle(R r, CancellationToken ct) => Results.Ok();
            }
            """));

    [Theory]
    [InlineData("public static IResult Handle(int r) => Results.Ok();")]
    [InlineData("public static IResult Handle() => Results.Ok();")]
    [InlineData("public IResult Handle(R r) => Results.Ok();")]
    public void Hwr104_HandleTakesTheRecordFirst(string handle) =>
        Assert.Equal(["HWR104"], Codes($$"""
            [Route("GET /x")]
            partial record R { {{handle}} }
            """));

    [Theory]
    [InlineData("public static string Handle(R r) => \"\";")]
    [InlineData("public static void Handle(R r) { }")]
    [InlineData("public static Task Handle(R r) => Task.CompletedTask;")]
    [InlineData("public static IAsyncEnumerable<string> Handle(R r) => default!;")]
    [InlineData("public static Task<IAsyncEnumerable<Patch>> Handle(R r) => default!;")]
    public void Hwr105_HandleReturnsAResultOrAStream(string handle) =>
        Assert.Equal(["HWR105"], Codes($$"""
            [Route("GET /x")]
            partial record R { {{handle}} }
            """));

    [Fact]
    public void Hwr106_PlaceholderNeedsAProperty() =>
        Assert.Equal(["HWR106"], Codes("""
            [Route("GET /x/{Id}")]
            partial record R(string? Name = null) { public static IResult Handle(R r) => Results.Ok(); }
            """));

    [Theory]
    [InlineData("object Thing", "GET /x")]
    [InlineData("TimeSpan Span", "GET /x")]
    [InlineData("int Page", "GET /x")]
    [InlineData("string? Id", "GET /x/{Id}")]
    public void Hwr107_PropertiesNeedSupportedTypes(string parameter, string pattern) =>
        Assert.Equal(["HWR107"], Codes($$"""
            [Route("{{pattern}}")]
            partial record R({{parameter}}) { public static IResult Handle(R r) => Results.Ok(); }
            """));

    [Fact]
    public void Hwr108_TwoRoutesCannotShareAVerbAndTemplate() =>
        Assert.Equal(["HWR108"], Codes("""
            [Route("GET /x/{Id}")]
            partial record A(int Id) { public static IResult Handle(A r) => Results.Ok(); }

            [Route("GET /X/{Key}")]
            partial record B(int Key) { public static IResult Handle(B r) => Results.Ok(); }

            [Route("POST /x/{Id}")]
            partial record C(int Id) { public static IResult Handle(C r) => Results.Ok(); }
            """));

    [Theory]
    [InlineData("FETCH /x")]
    [InlineData("get /x")]
    [InlineData("GET/x")]
    [InlineData("GET x")]
    [InlineData("GET /x/{*rest}")]
    [InlineData("GET /x?y=1")]
    [InlineData("GET /x/{")]
    [InlineData("GET /x/{id:int}")]
    public void Hwr109_PatternMustBeAVerbAndATemplate(string pattern) =>
        Assert.Equal(["HWR109"], Codes($$"""
            [Route("{{pattern}}")]
            partial record R { public static IResult Handle(R r) => Results.Ok(); }
            """));

    [Fact]
    public void Hwr110_RecordMustBeAtLeastInternal() =>
        Assert.Equal(["HWR110"], Codes("""
            partial class Outer
            {
                [Route("GET /x")]
                private partial record R { public static IResult Handle(R r) => Results.Ok(); }
            }
            """));

    [Fact]
    public void Hwr110_HandleMustBeAtLeastInternal() =>
        Assert.Equal(["HWR110"], Codes("""
            [Route("GET /x")]
            partial record R { private static IResult Handle(R r) => Results.Ok(); }
            """));

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Hwr111_GroupMustNotBeEmpty(string group) =>
        Assert.Equal(["HWR111"], Codes($$"""
            [Route("GET /x", Group = "{{group}}")]
            partial record R { public static IResult Handle(R r) => Results.Ok(); }
            """));

    [Fact]
    public void Hwr108_AppliesAcrossGroups() =>
        Assert.Equal(["HWR108"], Codes("""
            [Route("GET /x", Group = "one")]
            partial record A { public static IResult Handle(A r) => Results.Ok(); }

            [Route("GET /x", Group = "two")]
            partial record B { public static IResult Handle(B r) => Results.Ok(); }
            """));

    [Fact]
    public void ValidRoutesReportNothing() =>
        Assert.Empty(Codes(Sample));

    // ---- Generated code ----

    private const string Sample = """
        namespace Routes;

        public sealed class World { }
        public sealed class BoardFeed { public IAsyncEnumerable<Patch> Watch() => default!; }
        public enum Sort { Newest, Oldest }

        [Route("GET /play/{Token}")]
        public partial record PlayPage(string Token)
        {
            public static Page Handle(PlayPage r, World world) => null!;
        }

        [Route("POST /todos/{Id}/toggle")]
        public partial record ToggleTodo(int Id)
        {
            [Microsoft.AspNetCore.Authorization.AllowAnonymous]
            public static Patch Handle(ToggleTodo a, [Microsoft.AspNetCore.Mvc.FromServices] World p0) => null!;
        }

        [Route("GET /castle/live")]
        public partial record CastleLive
        {
            public static async IAsyncEnumerable<Patch> Handle(
                CastleLive r, BoardFeed feed, [Microsoft.AspNetCore.Mvc.FromHeader(Name = "Last-Event-ID")] string? lastEventId = null,
                [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct = default)
            {
                await Task.CompletedTask;
                yield break;
            }
        }

        public partial class CastlePage
        {
            [Route("GET /castle/{Id}")]
            public partial record Show(int Id)
            {
                public static Task<Page> Handle(Show r) => null!;
            }

            [Route("PUT /castle/{Id}/rename")]
            internal partial record Rename(int Id, string? Name = null)
            {
                internal static ValueTask<IResult> Handle(Rename r) => default;
            }
        }

        [Route("GET /fonts/{Name}.woff2", External = true)]
        public partial record FontRoute(string Name);

        [Route("GET /search")]
        public partial record Search(string? Q = null, Sort? By = null, int Page = 1, Sort Order = Sort.Oldest, DateTime? Since = null)
        {
            public static IResult Handle(Search r) => Results.Ok();
        }

        [Route("DELETE /note")]
        internal partial record DeleteNote
        {
            internal static Task<IResult> Handle(DeleteNote r, HttpContext group) => Task.FromResult(Results.NoContent());
        }

        [Route("GET /settings/profile", Group = "settings")]
        public partial record SettingsProfile
        {
            public static Page Handle(SettingsProfile r) => null!;
        }
        """;

    private static readonly Lazy<GeneratorDriverRunResult> SampleRun = new(() => Run(Sample, emitEndpoints: true).Result);

    public static TheoryData<string> SampleFiles() => new(SampleRun.Value.Results.Single().GeneratedSources.Select(s => s.HintName).Order());

    private static string Generated(string hintName) =>
        SampleRun.Value.Results.Single().GeneratedSources.Single(s => s.HintName == hintName).SourceText.ToString().ReplaceLineEndings("\n");

    [Theory]
    [MemberData(nameof(SampleFiles))]
    public void GeneratedCodeMatchesSnapshot(string hintName)
    {
        var actual = Generated(hintName);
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
    public void SampleGeneratesOneFilePerRouteAndOneMap() =>
        Assert.Equal(
            [
                "Hyper.GeneratedRoutes.g.cs",
                "Routes.CastleLive.Route.g.cs",
                "Routes.CastlePage.Rename.Route.g.cs",
                "Routes.CastlePage.Show.Route.g.cs",
                "Routes.DeleteNote.Route.g.cs",
                "Routes.FontRoute.Route.g.cs",
                "Routes.PlayPage.Route.g.cs",
                "Routes.Search.Route.g.cs",
                "Routes.SettingsProfile.Route.g.cs",
                "Routes.ToggleTodo.Route.g.cs",
            ],
            SampleRun.Value.Results.Single().GeneratedSources.Select(s => s.HintName).Order(StringComparer.Ordinal));

    [Fact]
    public void SampleCompiles() =>
        Assert.Empty(Errors(Run(Sample, emitEndpoints: true).Output));

    [Fact]
    public void DefaultGeneratorEmitsOnlyUrlRecords() =>
        Assert.Equal(
            SampleRun.Value.Results.Single().GeneratedSources.Select(s => s.HintName).Where(name => name != "Hyper.GeneratedRoutes.g.cs").Order(),
            Run(Sample).Result.Results.Single().GeneratedSources.Select(s => s.HintName).Order());

    [Fact]
    public void EndpointModeOmitsTheMapWhenThereAreNoRoutes() =>
        Assert.Empty(Run("", emitEndpoints: true).Result.Results.Single().GeneratedSources);

    [Fact]
    public void PageRouteWithAParameterEscapesItsValue()
    {
        var code = Generated("Routes.PlayPage.Route.g.cs");
        Assert.Contains("public partial record PlayPage : global::Hyper.IRoute", code);
        Assert.Contains("public string Method => \"GET\";", code);
        Assert.Contains("string.Concat(\"/play/\", global::System.Uri.EscapeDataString(this.Token))", code);
        Assert.DoesNotContain("BindAsync", code);
    }

    [Fact]
    public void PostActionFormatsAnIntegerWithTheInvariantCulture()
    {
        var code = Generated("Routes.ToggleTodo.Route.g.cs");
        Assert.Contains("public string Method => \"POST\";", code);
        Assert.Contains("this.Id.ToString(null, global::System.Globalization.CultureInfo.InvariantCulture)", code);
    }

    [Fact]
    public void StreamGetsALambdaThatKeepsTheParametersAndTheirAttributes()
    {
        var map = Generated("Hyper.GeneratedRoutes.g.cs");
        Assert.Contains(
            "endpoints.MapGet(\"/castle/live\", (global::System.Delegate)(static (global::Routes.BoardFeed feed, " +
            "[global::Microsoft.AspNetCore.Mvc.FromHeaderAttribute(Name = \"Last-Event-ID\")] string? lastEventId = null, " +
            "global::System.Threading.CancellationToken ct = default) => " +
            "global::Hyper.Patch.Stream(_ => global::Routes.CastleLive.Handle(new global::Routes.CastleLive(), feed, lastEventId, ct))));",
            map);
    }

    [Fact]
    public void RegularRoutesBindTheRecordAlongsideOtherHandlerParameters()
    {
        var map = Generated("Hyper.GeneratedRoutes.g.cs");
        Assert.Contains(
            "endpoints.MapPost(\"/todos/{Id}/toggle\", (global::System.Delegate)([global::Microsoft.AspNetCore.Authorization.AllowAnonymousAttribute] static (" +
            "[global::Microsoft.AspNetCore.Mvc.FromRouteAttribute(Name = \"Id\")] int _p0, " +
            "[global::Microsoft.AspNetCore.Mvc.FromServicesAttribute] global::Routes.World p0) => " +
            "global::Routes.ToggleTodo.Handle(new global::Routes.ToggleTodo(_p0), p0)));",
            map);
        Assert.Contains(
            "[global::Microsoft.AspNetCore.Mvc.FromRouteAttribute(Name = \"Id\")] int p0, " +
            "[global::Microsoft.AspNetCore.Mvc.FromQueryAttribute(Name = \"name\")] string? p1 = null",
            map);
    }

    [Fact]
    public void NestedRecordSitsInsideItsPartialContainers()
    {
        var code = Generated("Routes.CastlePage.Rename.Route.g.cs");
        Assert.Contains("namespace Routes;", code);
        Assert.Contains("public partial class CastlePage\n{\n    internal partial record Rename : global::Hyper.IRoute\n    {", code);
    }

    [Fact]
    public void ExternalRouteBuildsUrlsButHasNoBindingAndNoEndpoint()
    {
        var code = Generated("Routes.FontRoute.Route.g.cs");
        Assert.Contains("\"/fonts/\", global::System.Uri.EscapeDataString(this.Name), \".woff2\"", code);
        Assert.DoesNotContain("BindAsync", code);
        Assert.DoesNotContain("FontRoute", Generated("Hyper.GeneratedRoutes.g.cs"));
    }

    [Fact]
    public void QueryPropertiesAreAppendedWhenTheyAreNotNull()
    {
        var code = Generated("Routes.Search.Route.g.cs");
        Assert.Contains("if (this.Q is { } value0)", code);
        Assert.Contains("url.Append(separator).Append(\"q=\")", code);
        Assert.Contains("this.Order.ToString()", code);
        Assert.Contains("[global::Microsoft.AspNetCore.Mvc.FromQueryAttribute(Name = \"order\")] global::Routes.Sort p3 = (global::Routes.Sort)(1)", Generated("Hyper.GeneratedRoutes.g.cs"));
    }

    // ---- Running the generated code ----

    private const string RoundTrip = """
        namespace RoundTrip;

        public enum Color { Red, Green, Blue }

        public sealed class Probe { }
        public static class Sink { public static object? Last; public static string? Tag; }

        [Route("GET /all/{S}/{B}/{C}/{I8}/{U8}/{I16}/{U16}/{I32}/{U32}/{I64}/{U64}/{I128}/{U128}/{N}/{UN}/{G}/{D}/{T}/{Dt}/{Dto}/{F64}/{F32}/{M}/{E}")]
        public partial record AllPath(
            string S, bool B, char C, sbyte I8, byte U8, short I16, ushort U16, int I32, uint U32, long I64, ulong U64,
            Int128 I128, UInt128 U128, nint N, nuint UN, Guid G, DateOnly D, TimeOnly T, DateTime Dt, DateTimeOffset Dto,
            double F64, float F32, decimal M, Color E)
        {
            public static IResult Handle(AllPath r) { Sink.Last = r; return Results.Ok(); }
        }

        [Route("GET /q")]
        public partial record AllQuery(
            string? S = null, bool? B = null, char? C = null, sbyte? I8 = null, byte? U8 = null, short? I16 = null, ushort? U16 = null,
            int? I32 = null, uint? U32 = null, long? I64 = null, ulong? U64 = null, Int128? I128 = null, UInt128? U128 = null,
            nint? N = null, nuint? UN = null, Guid? G = null, DateOnly? D = null, TimeOnly? T = null, DateTime? Dt = null,
            DateTimeOffset? Dto = null, double? F64 = null, float? F32 = null, decimal? M = null, Color? E = null)
        {
            public static IResult Handle(AllQuery r) { Sink.Last = r; return Results.Ok(); }
        }

        [Route("POST /d/{Id}")]
        public partial record Defaulted(int Id, int Page = 3, Color E = Color.Blue, string Q = "x y", decimal M = 1.5m, Guid G = default)
        {
            public static IResult Handle(Defaulted r, [Microsoft.AspNetCore.Mvc.FromServices] Probe p0,
                [Microsoft.AspNetCore.Mvc.FromHeader(Name = "X-Tag")] string tag = "untagged")
            {
                ArgumentNullException.ThrowIfNull(p0);
                Sink.Last = r;
                Sink.Tag = tag;
                return Results.Ok();
            }
        }

        [Route("GET /camel")]
        public partial record Camel(long? Since = null, int? UserID = null)
        {
            public static IResult Handle(Camel r) { Sink.Last = r; return Results.Ok(); }
        }

        public partial class Pages
        {
            [Route("GET /pages/{Slug}")]
            public partial record Show(string Slug)
            {
                public static Task<IResult> Handle(Show r) { Sink.Last = r; return Task.FromResult(Results.Ok()); }
            }

            [Route("GET /pages/{Slug}/live")]
            public partial record Live(string Slug)
            {
                public static async IAsyncEnumerable<Patch> Handle(Live r, CancellationToken ct)
                {
                    Sink.Last = r;
                    await Task.CompletedTask;
                    yield break;
                }
            }
        }
        """;

    private static Assembly Load(string source)
    {
        var (_, output) = Run(source, emitEndpoints: true);
        var errors = Errors(output);
        Assert.True(errors.Length == 0, string.Join("\n", errors));
        using var stream = new MemoryStream();
        var emit = output.Emit(stream, cancellationToken: TestContext.Current.CancellationToken);
        Assert.True(emit.Success, string.Join("\n", emit.Diagnostics));
        return Assembly.Load(stream.ToArray());
    }

    private static readonly Lazy<Assembly> RoundTripAssembly = new(() => Load(RoundTrip));

    [Fact]
    public async Task GeneratedSessionStreamRouteKeepsAuthorizationMetadata()
    {
        const string source = """
            namespace StreamRoute;
            [Route("GET /guarded")]
            public partial record Watch
            {
                [Microsoft.AspNetCore.Authorization.Authorize, Hyper.SessionStream]
                public static IResult Handle(Watch route) => Patch.Stream(_ => Feed());

                private static async IAsyncEnumerable<Patch> Feed()
                {
                    await Task.CompletedTask;
                    yield break;
                }
            }
            """;
        var assembly = Load(source);
        await using var app = WebApplication.CreateBuilder().Build();
        assembly.GetType("Hyper.Generated.GeneratedRoutes", throwOnError: true)!
            .GetMethod("MapRoutes")!.Invoke(null, [(IEndpointRouteBuilder)app, null]);
        var endpoint = Assert.Single(((IEndpointRouteBuilder)app).DataSources.SelectMany(source => source.Endpoints));
        Assert.NotNull(endpoint.Metadata.GetMetadata<Microsoft.AspNetCore.Authorization.IAuthorizeData>());
        Assert.NotNull(endpoint.Metadata.GetMetadata<SessionStreamAttribute>());
    }

    // ---- Groups ----

    private const string Grouped = """
        namespace Grouped;

        [Route("GET /a")]
        public partial record A { public static IResult Handle(A r) => Results.Ok(); }

        [Route("GET /b/{Id}")]
        public partial record B(int Id) { public static IResult Handle(B r) => Results.Ok(); }

        [Route("GET /settings/one", Group = "settings")]
        public partial record One { public static IResult Handle(One r) => Results.Ok(); }

        [Route("POST /settings/two", Group = "settings")]
        public partial record Two { public static IResult Handle(Two r) => Results.Ok(); }

        [Route("GET /admin", Group = "admin")]
        public partial record Admin { public static IResult Handle(Admin r) => Results.Ok(); }
        """;

    private static readonly Lazy<Assembly> GroupedAssembly = new(() => Load(Grouped));

    /// <summary>Stands in for a layout: a convention on a group adds it to the metadata of every endpoint in the group.</summary>
    private sealed record Layout(string Name);

    private static void MapGrouped(IEndpointRouteBuilder builder, string? group) =>
        GroupedAssembly.Value.GetType("Hyper.Generated.GeneratedRoutes", throwOnError: true)!
            .GetMethod("MapRoutes")!.Invoke(null, [builder, group]);

    private static string[] Served(IEndpointRouteBuilder app) =>
        app.DataSources.SelectMany(d => d.Endpoints).OfType<RouteEndpoint>()
            .Select(e => $"{e.Metadata.GetMetadata<HttpMethodMetadata>()!.HttpMethods.Single()} {e.RoutePattern.RawText} {e.Metadata.GetMetadata<Layout>()?.Name ?? "-"}")
            .Order(StringComparer.Ordinal)
            .ToArray();

    [Fact]
    public async Task MapRoutesWithoutAGroupMapsOnlyTheUngroupedRoutes()
    {
        await using var app = WebApplication.CreateBuilder().Build();
        MapGrouped(app, null);
        Assert.Equal(["GET /a -", "GET /b/{Id} -"], Served(app));
    }

    [Fact]
    public async Task MapRoutesWithAGroupMapsOnlyThatGroup()
    {
        await using var app = WebApplication.CreateBuilder().Build();
        MapGrouped(app, "settings");
        Assert.Equal(["GET /settings/one -", "POST /settings/two -"], Served(app));
    }

    [Fact]
    public async Task MapRoutesWithAnUnknownGroupDoesNothing()
    {
        await using var app = WebApplication.CreateBuilder().Build();
        MapGrouped(app, "nobody");
        Assert.Empty(Served(app));
    }

    [Fact]
    public async Task EachRouteIsServedOnceUnderTheMetadataOfItsOwnGroupBuilder()
    {
        await using var app = WebApplication.CreateBuilder().Build();
        var site = app.MapGroup("").WithMetadata(new Layout("site"));
        var settings = app.MapGroup("").WithMetadata(new Layout("settings"));
        MapGrouped(site, null);
        MapGrouped(settings, "settings");
        Assert.Equal(
            ["GET /a site", "GET /b/{Id} site", "GET /settings/one settings", "POST /settings/two settings"],
            Served(app));
    }


    // ---- Libraries ----

    private static (MetadataReference Reference, byte[] Image) Library(string name, string source, bool expose)
    {
        var compilation = CSharpCompilation.Create(name, [CSharpSyntaxTree.ParseText(Header + source, Parse)], References,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));
        CSharpGeneratorDriver.Create([new RouteGenerator(emitEndpoints: true, exposeRoutes: expose).AsSourceGenerator()], parseOptions: Parse)
            .RunGeneratorsAndUpdateCompilation(compilation, out var output, out _, TestContext.Current.CancellationToken);
        Assert.Empty(Errors(output));
        using var stream = new MemoryStream();
        Assert.True(output.Emit(stream, cancellationToken: TestContext.Current.CancellationToken).Success);
        var image = stream.ToArray();
        return (MetadataReference.CreateFromImage(image), image);
    }

    [Fact]
    public async Task AHostMapsTheRoutesOfTwoLibrariesThatBothDeclareRoutes()
    {
        var (first, firstImage) = Library("Acme.Shared-Ui", """
            namespace One;
            [Route("GET /one")]
            public partial record First { public static IResult Handle(First r) => Results.Ok(); }
            [Route("GET /one/admin", Group = "admin")]
            public partial record FirstAdmin { public static IResult Handle(FirstAdmin r) => Results.Ok(); }
            """, expose: true);
        var (second, secondImage) = Library("Acme.Billing", """
            namespace Two;
            [Route("GET /two")]
            public partial record Second { public static IResult Handle(Second r) => Results.Ok(); }
            """, expose: true);

        var host = CSharpCompilation.Create("Host",
            [CSharpSyntaxTree.ParseText("""
                using Microsoft.AspNetCore.Routing;
                using Hyper.Generated;
                public static class Entry
                {
                    public static void Map(IEndpointRouteBuilder app)
                    {
                        app.MapAcmeSharedUiRoutes();
                        app.MapAcmeSharedUiRoutes("admin");
                        app.MapAcmeBillingRoutes();
                    }
                }
                """, Parse, cancellationToken: TestContext.Current.CancellationToken)],
            [.. References, first, second],
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));
        Assert.Empty(Errors(host));

        using var hostImage = new MemoryStream();
        Assert.True(host.Emit(hostImage, cancellationToken: TestContext.Current.CancellationToken).Success);
        await using var app = WebApplication.CreateBuilder().Build();
        var libraries = new[] { Assembly.Load(firstImage), Assembly.Load(secondImage) };
        ResolveEventHandler resolve = (_, e) => libraries.FirstOrDefault(a => a.FullName == e.Name);
        AppDomain.CurrentDomain.AssemblyResolve += resolve;
        try
        {
            Assembly.Load(hostImage.ToArray()).GetType("Entry", throwOnError: true)!.GetMethod("Map")!.Invoke(null, [app]);
        }
        finally
        {
            AppDomain.CurrentDomain.AssemblyResolve -= resolve;
        }

        Assert.Equal(["GET /one -", "GET /one/admin -", "GET /two -"], Served(app));
    }

    [Fact]
    public void ALibraryExposesNoPublicRoutesUnlessAskedTo()
    {
        var (result, _) = Run("""
            [Route("GET /x")]
            public partial record X { public static IResult Handle(X r) => Results.Ok(); }
            """, emitEndpoints: true);
        var map = result.Results.Single().GeneratedSources.Single(s => s.HintName == "Hyper.GeneratedRoutes.g.cs").SourceText.ToString();
        Assert.DoesNotContain("public static class", map);
    }

    [Theory]
    [InlineData("Acme.Shared-Ui", "AcmeSharedUi")]
    [InlineData("acme.billing", "AcmeBilling")]
    [InlineData("3d.Maps", "_3dMaps")]
    public void PublicRoutesNameIsAnIdentifierBuiltFromTheAssemblyName(string assembly, string expected) =>
        Assert.Equal(expected, RouteGenerator.PublicRoutesName(assembly));

    private static Type Route(string name) => RoundTripAssembly.Value.GetType("RoundTrip." + name, throwOnError: true)!;

    private static object Make(string name, params object?[] arguments) => Activator.CreateInstance(Route(name), arguments)!;

    private static string UrlOf(object route) => (string)route.GetType().GetProperty("Url")!.GetValue(route)!;

    private static object AllPathSample() => Make("AllPath",
        "a b?&#%é+\\:;@", true, 'é', (sbyte)-8, (byte)200, (short)-1600, (ushort)60000, -123456, 4000000000u, -9000000000000L,
        18000000000000000000UL, new Int128(1, 2), new UInt128(3, 4), (nint)(-42), (nuint)42,
        Guid.Parse("0f8fad5b-d9cb-469f-a165-70867728950e"), new DateOnly(2024, 3, 5), new TimeOnly(6, 7, 8, 9),
        new DateTime(2024, 3, 5, 6, 7, 8, 9, DateTimeKind.Utc), new DateTimeOffset(2024, 3, 5, 6, 7, 8, 9, TimeSpan.FromHours(-5)),
        1.5e-7, 3.14f, 1234.5600m, Enum.Parse(Route("Color"), "Green"));

    private static object AllQuerySample() => Make("AllQuery",
        "a/b c?&#%é+\\:;@", true, 'é', (sbyte)-8, (byte)200, (short)-1600, (ushort)60000, -123456, 4000000000u, -9000000000000L,
        18000000000000000000UL, new Int128(1, 2), new UInt128(3, 4), (nint)(-42), (nuint)42,
        Guid.Parse("0f8fad5b-d9cb-469f-a165-70867728950e"), new DateOnly(2024, 3, 5), new TimeOnly(6, 7, 8, 9),
        new DateTime(2024, 3, 5, 6, 7, 8, 9, DateTimeKind.Utc), new DateTimeOffset(2024, 3, 5, 6, 7, 8, 9, TimeSpan.FromHours(-5)),
        1.5e-7, 3.14f, 1234.5600m, Enum.Parse(Route("Color"), "Blue"));

    [Fact]
    public void UrlEscapesSlashesAndSpacesInPathValues()
    {
        Assert.Equal("/pages/a%2Fb%20c", UrlOf(Make("Pages+Show", "a/b c")));
        Assert.Equal("/pages/a%2Fb%20c/live", UrlOf(Make("Pages+Live", "a/b c")));
    }

    [Fact]
    public void UrlOmitsNullQueryValuesAndSeparatesTheOthers()
    {
        var all = Route("AllQuery");
        Assert.Equal("/q", UrlOf(Activator.CreateInstance(all, Enumerable.Repeat<object?>(null, 24).ToArray())!));
        var one = Activator.CreateInstance(all, [null, true, .. Enumerable.Repeat<object?>(null, 21), Enum.Parse(Route("Color"), "Green")])!;
        Assert.Equal("/q?b=true&e=Green", UrlOf(one));
        Assert.Equal("/q?s=a%2Fb%20c%3F%26%23%25%C3%A9%2B%5C%3A%3B%40", UrlOf(Activator.CreateInstance(all, ["a/b c?&#%é+\\:;@", .. Enumerable.Repeat<object?>(null, 23)])!));
    }

    [Fact]
    public void UrlAppendsDefaultedQueryValues() =>
        Assert.Equal("/d/7?page=3&e=Blue&q=x%20y&m=1.5&g=00000000-0000-0000-0000-000000000000", UrlOf(Make("Defaulted", 7, 3, Enum.Parse(Route("Color"), "Blue"), "x y", 1.5m, Guid.Empty)));

    [Fact]
    public void UrlWritesQueryKeysInCamelCase() =>
        Assert.Equal("/camel?since=17&userID=5", UrlOf(Make("Camel", 17L, 5)));

    [Fact]
    public async Task RoutesRoundTripThroughARealHost()
    {
        var ct = TestContext.Current.CancellationToken;
        var builder = WebApplication.CreateBuilder();
        builder.Services.AddSingleton(RoundTripAssembly.Value.GetType("RoundTrip.Probe", throwOnError: true)!);
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        await using var app = builder.Build();
        app.Use(async (context, next) =>
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");
            await next(context);
        });
        RoundTripAssembly.Value.GetType("Hyper.Generated.GeneratedRoutes", throwOnError: true)!
            .GetMethod("MapRoutes")!.Invoke(null, [(IEndpointRouteBuilder)app, null]);
        await app.StartAsync(ct);
        try
        {
            using var client = new HttpClient { BaseAddress = new Uri(app.Urls.First()) };
            var sink = RoundTripAssembly.Value.GetType("RoundTrip.Sink", throwOnError: true)!.GetField("Last")!;

            async Task<HttpStatusCode> Send(HttpMethod method, string url, string? tag = null)
            {
                sink.SetValue(null, null);
                using var request = new HttpRequestMessage(method, url);
                if (tag is not null) request.Headers.Add("X-Tag", tag);
                using var response = await client.SendAsync(request, ct);
                return response.StatusCode;
            }

            async Task RoundTripOf(object expected, string verb)
            {
                var url = UrlOf(expected);
                var status = await Send(new HttpMethod(verb), url);
                Assert.True(status == HttpStatusCode.OK, $"{verb} {url} gave {(int)status}");
                var bound = sink.GetValue(null);
                Assert.NotNull(bound);
                Assert.Equal(expected, bound);
                Assert.Equal(url, UrlOf(bound));
            }

            await RoundTripOf(AllPathSample(), "GET");
            await RoundTripOf(AllQuerySample(), "GET");
            await RoundTripOf(Activator.CreateInstance(Route("AllQuery"), Enumerable.Repeat<object?>(null, 24).ToArray())!, "GET");
            await RoundTripOf(Make("Defaulted", 7, 3, Enum.Parse(Route("Color"), "Blue"), "x y", 1.5m, Guid.Empty), "POST");
            await RoundTripOf(Make("Defaulted", 7, 8, Enum.Parse(Route("Color"), "Red"), "a/b&c", 0.25m, Guid.NewGuid()), "POST");
            await RoundTripOf(Make("Pages+Show", "plain slug"), "GET");
            await RoundTripOf(Make("Pages+Live", "plain slug"), "GET");
            await RoundTripOf(Make("Camel", 17L, 5), "GET");
            await RoundTripOf(Make("Camel", null, 5), "GET");

            var blue = Enum.Parse(Route("Color"), "Blue");
            var green = Enum.Parse(Route("Color"), "Green");
            var tag = sink.DeclaringType!.GetField("Tag")!;
            Assert.Equal(HttpStatusCode.OK, await Send(HttpMethod.Post, "/d/7"));
            Assert.Equal(Make("Defaulted", 7, 3, blue, "x y", 1.5m, Guid.Empty), sink.GetValue(null));
            Assert.Equal("untagged", tag.GetValue(null));

            foreach (var query in new[] { "?e=Green&Q=hello%20there&page=9", "?E=Green&q=hello%20there&Page=9" })
            {
                Assert.Equal(HttpStatusCode.OK, await Send(HttpMethod.Post, "/d/7" + query, "present"));
                Assert.Equal(Make("Defaulted", 7, 9, green, "hello there", 1.5m, Guid.Empty), sink.GetValue(null));
                Assert.Equal("present", tag.GetValue(null));
            }

            foreach (var query in new[] { "?Since=17&UserID=5", "?SINCE=17&userid=5" })
            {
                Assert.Equal(HttpStatusCode.OK, await Send(HttpMethod.Get, "/camel" + query));
                Assert.Equal(Make("Camel", 17L, 5), sink.GetValue(null));
            }

            Assert.Equal(HttpStatusCode.OK, await Send(HttpMethod.Post, "/d/7?M=2.25"));
            var bound = sink.GetValue(null);
            Assert.Equal(Make("Defaulted", 7, 3, blue, "x y", 2.25m, Guid.Empty), bound);
            Assert.Contains("m=2.25", UrlOf(bound!));

            // Kestrel keeps an encoded slash in a route value. The generator must not decode it again.
            Assert.Equal(HttpStatusCode.OK, await Send(HttpMethod.Get, UrlOf(Make("Pages+Show", "a/b c"))));
            Assert.Equal(Make("Pages+Show", "a%2Fb c"), sink.GetValue(null));
            Assert.Equal(HttpStatusCode.OK, await Send(HttpMethod.Get, UrlOf(Make("Pages+Live", "a/b c"))));
            Assert.Equal(Make("Pages+Live", "a%2Fb c"), sink.GetValue(null));

            foreach (var url in new[] { "/d/abc", "/d/7?Page=x", "/d/7?E=Purple", "/d/7?M=1,5x" })
            {
                Assert.Equal(HttpStatusCode.BadRequest, await Send(HttpMethod.Post, url));
                Assert.Null(sink.GetValue(null));
            }

            Assert.Equal(HttpStatusCode.NotFound, await Send(HttpMethod.Post, "/d"));
            Assert.Null(sink.GetValue(null));
            Assert.Equal(HttpStatusCode.MethodNotAllowed, await Send(HttpMethod.Get, "/d/7"));
        }
        finally
        {
            await app.StopAsync(ct);
        }
    }
}
