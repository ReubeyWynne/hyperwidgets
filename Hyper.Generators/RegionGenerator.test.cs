using System.Collections.Immutable;
using System.Net;
using System.Reflection;
using System.Security.Claims;
using Hyper.Generators;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Routing;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Hyper.Tests;

/// <summary>
/// Exercises region lowering, design-time generation, prebuild pipeline output, diagnostics,
/// DI isolation, metadata forwarding, and real Kestrel endpoint execution.
/// </summary>
public sealed class RegionGeneratorTests
{
    private const string Header = """
        using System;
        using System.Collections.Generic;
        using System.Security.Claims;
        using System.Threading;
        using System.Threading.Tasks;
        using Hyper;
        using Microsoft.AspNetCore.Authorization;
        using Microsoft.AspNetCore.Http;
        using Microsoft.AspNetCore.Mvc;
        using Microsoft.AspNetCore.RateLimiting;
        using Microsoft.Extensions.DependencyInjection;
        using RouteAttribute = Hyper.RouteAttribute;
        using static Hyper.Widgets;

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

    private sealed class TestOptionsProvider(bool designTimeBuild) : AnalyzerConfigOptionsProvider
    {
        private sealed class Global(bool designTimeBuild) : AnalyzerConfigOptions
        {
            public override bool TryGetValue(string key, out string value)
            {
                if (designTimeBuild && key == "build_property.DesignTimeBuild")
                {
                    value = "true";
                    return true;
                }
                value = "";
                return false;
            }
        }

        private sealed class Empty : AnalyzerConfigOptions
        {
            public override bool TryGetValue(string key, out string value)
            {
                value = "";
                return false;
            }
        }

        private readonly AnalyzerConfigOptions global = new Global(designTimeBuild);
        private static readonly AnalyzerConfigOptions empty = new Empty();

        public override AnalyzerConfigOptions GlobalOptions => global;
        public override AnalyzerConfigOptions GetOptions(SyntaxTree tree) => empty;
        public override AnalyzerConfigOptions GetOptions(AdditionalText textFile) => empty;
    }

    private static CSharpCompilation Compile(string source, string? extraTree = null)
    {
        var trees = new List<SyntaxTree> { CSharpSyntaxTree.ParseText(Header + source, Parse, path: "TestRegions.cs") };
        if (extraTree is not null)
            trees.Add(CSharpSyntaxTree.ParseText(extraTree, Parse, path: "Prebuilt.g.cs"));
        return CSharpCompilation.Create(
            "RegionSamples" + Interlocked.Increment(ref assemblies),
            trees,
            References,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));
    }

    private static (List<Diagnostic> LoweringDiagnostics, GeneratorDriverRunResult RouteResult, Compilation Output, string LoweredSource) RunPrebuild(
        string source, bool emitEndpoints = true)
    {
        var compilation = Compile(source);
        var diagnostics = new List<Diagnostic>();
        var lowered = RegionLowering.Generate(compilation, diagnostics.Add);
        if (lowered.Length > 0)
            compilation = compilation.AddSyntaxTrees(CSharpSyntaxTree.ParseText(lowered, Parse, path: "LoweredRegions.g.cs"));

        var generator = emitEndpoints ? new RouteGenerator(emitEndpoints: true) : new RouteGenerator();
        var driver = CSharpGeneratorDriver.Create([generator.AsSourceGenerator()], parseOptions: Parse)
            .RunGeneratorsAndUpdateCompilation(compilation, out var output, out _, TestContext.Current.CancellationToken);
        return (diagnostics, driver.GetRunResult(), output, lowered);
    }

    private static (GeneratorDriverRunResult Result, Compilation Output) RunDesignTime(
        string source, bool designTimeBuild = false, string? extraTree = null)
    {
        var compilation = Compile(source, extraTree);
        var driver = CSharpGeneratorDriver.Create(
                generators: [new RegionDesignTimeGenerator().AsSourceGenerator(), new RouteGenerator().AsSourceGenerator()],
                optionsProvider: new TestOptionsProvider(designTimeBuild),
                parseOptions: Parse)
            .RunGeneratorsAndUpdateCompilation(compilation, out var output, out _, TestContext.Current.CancellationToken);
        return (driver.GetRunResult(), output);
    }

    private static string[] Errors(Compilation output) =>
        output.GetDiagnostics(TestContext.Current.CancellationToken)
            .Where(d => d.Severity == DiagnosticSeverity.Error)
            .Select(d => d.ToString())
            .ToArray();

    private static Assembly EmitAssembly(Compilation compilation)
    {
        using var pe = new MemoryStream();
        var result = compilation.Emit(pe, cancellationToken: TestContext.Current.CancellationToken);
        Assert.True(result.Success, string.Join(Environment.NewLine, result.Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error)));
        return Assembly.Load(pe.ToArray());
    }

    // ---- Prebuild pipeline & runtime round-trip ----

    private const string PipelineSource = """
        namespace Sample;

        public sealed class LoadTracker
        {
            public int Hits;
        }

        public sealed class CommandTracker
        {
            public int Hits;
            public string? LastScope;
            public string? LastSort;
            public int LastPage;
            public int LastOrderId;
        }

        public sealed class KeyedDep(string label)
        {
            public string Label { get; } = label;
        }

        public sealed class OptionalDep;

        [Region("/regions/orders/{Scope}")]
        public sealed partial record OrdersTable(string Scope, string? Sort = null, int Page = 1) : Region
        {
            public string ExposeKey => Key!.Value;
            public string ExposeRefreshUrl => RefreshUrl;
            public Expr RefreshCurrentExpr => Actions.Refresh();
            public Expr RefreshSortedExpr(string? sort, int page) => Actions.Refresh(this with { Sort = sort, Page = page });
            public Expr RefreshWithHistoryExpr(string? sort, int page) => Actions.Refresh(this with { Sort = sort, Page = page }, history: true);
            public Expr ArchiveExpr(int orderId) => Actions.Archive(orderId);
            public Expr CancelSameNameExpr(string __region) => Actions.Cancel(__region);

            protected override Widget Placeholder() => Text("Loading orders...");

            [Load]
            public Widget Load(
                LoadTracker tracker,
                ClaimsPrincipal user,
                HttpContext http,
                HttpRequest request,
                IServiceProvider services,
                [FromKeyedServices("primary")] KeyedDep keyed,
                OptionalDep? optional,
                CancellationToken ct)
            {
                Interlocked.Increment(ref tracker.Hits);
                var who = user.Identity?.Name ?? "anon";
                var path = http.Request.Path.Value;
                var querySort = request.Query["sort"].ToString();
                var resolved = services.GetRequiredService<LoadTracker>();
                var opt = optional is null ? "none" : "present";
                return Text($"orders:{Scope}:{Sort ?? "default"}:{Page}:{who}:{path}:{querySort}:{keyed.Label}:{opt}:{resolved == tracker}:{!ct.CanBeCanceled || ct != CancellationToken.None}", key: "orders-body");
            }

            [Command("POST /{orderId}/archive")]
            public Patch Archive(int orderId, CommandTracker cmd)
            {
                Interlocked.Increment(ref cmd.Hits);
                cmd.LastScope = Scope;
                cmd.LastSort = Sort;
                cmd.LastPage = Page;
                cmd.LastOrderId = orderId;
                return Replace(Text($"archived:{orderId}:{Scope}:{Sort}:{Page}", key: "orders-body"));
            }

            [Command("DELETE /{__region}/cancel")]
            public Patch Cancel(string __region) =>
                Replace(Text($"cancelled:{__region}:{Scope}:{Sort}", key: "orders-body"));
        }

        [Region("/regions/async-task")]
        public sealed partial record AsyncTaskRegion : Region
        {
            protected override Widget Placeholder() => Text("...");
            [Load]
            public async Task<Widget> LoadAsync(CancellationToken ct)
            {
                await Task.Yield();
                return Text("task-ok");
            }
        }

        [Region("/regions/async-valuetask")]
        public sealed partial record AsyncValueTaskRegion : Region
        {
            protected override Widget Placeholder() => Text("...");
            [Load]
            public async ValueTask<Widget> LoadAsync(HttpContext http)
            {
                await Task.Yield();
                return Text($"valuetask-ok:{http.Request.Path}");
            }
        }

        [Region("/regions/isolated-params/{Scope}")]
        public sealed partial record ParamNamesRegion(string Scope) : Region
        {
            protected override Widget Placeholder() => Text("...");
            [Load]
            public Widget Load(HttpContext http, CancellationToken ct, LoadTracker route, OptionalDep? region = null) =>
                Text($"iso:{Scope}:{http.Request.Method}:{route.Hits}:{(region is null ? "none" : "set")}");

            [Command("POST /update/{region}")]
            public Patch Update(string region, CommandTracker route, HttpContext http, CancellationToken ct)
            {
                route.LastScope = region + ":" + http.Request.Method;
                return Replace(Text("updated"));
            }
        }

        [Authorize(Roles = "admin")]
        [EnableRateLimiting("tight")]
        [Region("/regions/guarded")]
        public sealed partial record GuardedRegion : Region
        {
            protected override Widget Placeholder() => Text("guarded");
            [Load]
            public Widget Load() => Text("secret-load");

            [Authorize(Roles = "ops")]
            [Command("POST /rotate")]
            public Patch Rotate() => Replace(Text("rotated"));

            [AllowAnonymous]
            [Command("POST /ping")]
            public Patch Ping() => Replace(Text("pong"));
        }

        [Authorize(Roles = "admin")]
        [Region("/regions/anon-load")]
        public sealed partial record AnonLoadRegion : Region
        {
            protected override Widget Placeholder() => Text("...");
            [AllowAnonymous]
            [Load]
            public Widget Load() => Text("public-load");
        }

        [Route("GET /orders-host")]
        public sealed partial record OrdersHostPage(string Scope = "open", string? Sort = null, int Page = 1) : Page
        {
            public override string Title => "Orders";
            protected override Widget Scaffold() => new OrdersTable(Scope, Sort, Page);
            public static OrdersHostPage Handle(OrdersHostPage route) => route;
        }
        """;

    [Fact]
    public async Task PrebuildPipelineCompilesBindsAndExecutesOverKestrel()
    {
        var ct = TestContext.Current.CancellationToken;
        var (loweringDiagnostics, routeResult, output, _) = RunPrebuild(PipelineSource, emitEndpoints: true);
        Assert.Empty(loweringDiagnostics);
        Assert.Empty(routeResult.Diagnostics);
        Assert.Empty(Errors(output));

        var assembly = EmitAssembly(output);

        // Non-endpoint route mode also compiles cleanly (e.g. shared class libraries).
        var (_, noEndpointResult, noEndpointOutput, _) = RunPrebuild(PipelineSource, emitEndpoints: false);
        Assert.Empty(noEndpointResult.Diagnostics);
        Assert.Empty(Errors(noEndpointOutput));

        var tableType = assembly.GetType("Sample.OrdersTable", throwOnError: true)!;
        var taskRegionType = assembly.GetType("Sample.AsyncTaskRegion", throwOnError: true)!;
        var valueTaskRegionType = assembly.GetType("Sample.AsyncValueTaskRegion", throwOnError: true)!;
        var isoType = assembly.GetType("Sample.ParamNamesRegion", throwOnError: true)!;
        var hostPageType = assembly.GetType("Sample.OrdersHostPage", throwOnError: true)!;
        var loadTrackerType = assembly.GetType("Sample.LoadTracker", throwOnError: true)!;
        var cmdTrackerType = assembly.GetType("Sample.CommandTracker", throwOnError: true)!;
        var keyedDepType = assembly.GetType("Sample.KeyedDep", throwOnError: true)!;

        // DefaultKey ignores query parameters while RefreshUrl and Actions include them.
        var table = Activator.CreateInstance(tableType, "open", "date", 2)!;
        Assert.Equal("regions-orders-open", tableType.GetProperty("ExposeKey")!.GetValue(table));
        Assert.Equal("/regions/orders/open?sort=date&page=2", tableType.GetProperty("ExposeRefreshUrl")!.GetValue(table));
        var refreshExpr = (Expr)tableType.GetProperty("RefreshCurrentExpr")!.GetValue(table)!;
        Assert.Equal("@hyperRegion(\"regions-orders-open\", \"get\", \"/regions/orders/open?sort=date\\u0026page=2\", false)", refreshExpr.Code);
        var refreshSorted = (Expr)tableType.GetMethod("RefreshSortedExpr")!.Invoke(table, ["total", 1])!;
        Assert.Equal("@hyperRegion(\"regions-orders-open\", \"get\", \"/regions/orders/open?sort=total\\u0026page=1\", false)", refreshSorted.Code);
        var refreshRemembered = (Expr)tableType.GetMethod("RefreshWithHistoryExpr")!.Invoke(table, ["total", 1])!;
        Assert.Equal("@hyperRegion(\"regions-orders-open\", \"get\", \"/regions/orders/open?sort=total\\u0026page=1\", false, true)", refreshRemembered.Code);
        var archiveExpr = (Expr)tableType.GetMethod("ArchiveExpr")!.Invoke(table, [42])!;
        Assert.Equal("@hyperRegion(\"regions-orders-open\", \"post\", \"/regions/orders/open/42/archive?sort=date\\u0026page=2\", true)", archiveExpr.Code);
        var cancelExpr = (Expr)tableType.GetMethod("CancelSameNameExpr")!.Invoke(table, ["item-9"])!;
        Assert.Equal("@hyperRegion(\"regions-orders-open\", \"delete\", \"/regions/orders/open/item-9/cancel?sort=date\\u0026page=2\", true)", cancelExpr.Code);

        // Kestrel round-trip verifying SSR, GET refresh, DI isolation on [Command], async [Load], and metadata forwarding.
        var builder = WebApplication.CreateBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddHyper();
        builder.Services.AddSingleton(loadTrackerType);
        builder.Services.AddSingleton(cmdTrackerType);
        builder.Services.AddKeyedSingleton(keyedDepType, "primary", Activator.CreateInstance(keyedDepType, "keyed-ok")!);
        builder.Services.AddRateLimiter();
        builder.Services.AddAuthentication("Test").AddScheme<Microsoft.AspNetCore.Authentication.AuthenticationSchemeOptions, TestAuthHandler>("Test", null);
        builder.Services.AddAuthorization();

        await using var app = builder.Build();
        app.UseAuthentication();
        app.UseAuthorization();
        assembly.GetType("Hyper.Generated.GeneratedRoutes", throwOnError: true)!
            .GetMethod("MapRoutes")!.Invoke(null, [(IEndpointRouteBuilder)app, null]);

        // Verify attribute forwarding and deduplication on endpoints before starting requests.
        var endpoints = ((IEndpointRouteBuilder)app).DataSources.SelectMany(ds => ds.Endpoints).ToArray();
        Endpoint FindEndpoint(string verb, string pattern) => endpoints
            .OfType<RouteEndpoint>()
            .Single(e => e.RoutePattern.RawText == pattern &&
                         e.Metadata.GetMetadata<HttpMethodMetadata>()?.HttpMethods.Contains(verb) == true);

        var guardedLoad = FindEndpoint("GET", "/regions/guarded");
        Assert.NotNull(guardedLoad.Metadata.GetMetadata<EnableRateLimitingAttribute>());
        Assert.Equal("admin", guardedLoad.Metadata.GetMetadata<IAuthorizeData>()?.Roles);

        var guardedRotate = FindEndpoint("POST", "/regions/guarded/rotate");
        var rotateAuths = guardedRotate.Metadata.GetOrderedMetadata<IAuthorizeData>();
        // Class [Authorize] should not overwrite or duplicate when [Command] supplies [Authorize(Roles = "ops")] cleanly.
        Assert.Contains(rotateAuths, a => a.Roles == "ops");

        var guardedPing = FindEndpoint("POST", "/regions/guarded/ping");
        Assert.NotNull(guardedPing.Metadata.GetMetadata<IAllowAnonymous>());

        await app.StartAsync(ct);
        try
        {
            using var client = new HttpClient { BaseAddress = new Uri(app.Urls.First()) };
            var loadTracker = app.Services.GetRequiredService(loadTrackerType);
            var loadHitsField = loadTrackerType.GetField("Hits")!;
            var cmdTracker = app.Services.GetRequiredService(cmdTrackerType);
            var cmdHitsField = cmdTrackerType.GetField("Hits")!;

            // SSR page mounts OrdersTable and resolves all [Load] parameters.
            using var ssrReq = new HttpRequestMessage(HttpMethod.Get, "/orders-host?scope=open&sort=date&page=3");
            ssrReq.Headers.Add("X-Test-User", "alice");
            using var ssrResp = await client.SendAsync(ssrReq, ct);
            Assert.Equal(HttpStatusCode.OK, ssrResp.StatusCode);
            var ssrHtml = await ssrResp.Content.ReadAsStringAsync(ct);
            Assert.Contains("orders:open:date:3:alice:/orders-host:date:keyed-ok:none:True:True", ssrHtml);
            Assert.Equal(1, loadHitsField.GetValue(loadTracker));

            // GET refresh hits __LoadRoute directly and sends an SSE Replace patch.
            using var refreshReq = new HttpRequestMessage(HttpMethod.Get, "/regions/orders/open?sort=total&page=4");
            refreshReq.Headers.Add("X-Test-User", "bob");
            using var refreshResp = await client.SendAsync(refreshReq, ct);
            Assert.Equal(HttpStatusCode.OK, refreshResp.StatusCode);
            var refreshSse = await refreshResp.Content.ReadAsStringAsync(ct);
            Assert.Contains("id=\"regions-orders-open-content\"", refreshSse);
            Assert.Contains("orders:open:total:4:bob:/regions/orders/open:total:keyed-ok:none:True:True", refreshSse);
            Assert.Equal(2, loadHitsField.GetValue(loadTracker));

            // [Command] executes with region query params preserved without invoking or resolving [Load].
            var beforeLoadHits = (int)loadHitsField.GetValue(loadTracker)!;
            using var cmdResp = await client.PostAsync("/regions/orders/closed/99/archive?sort=name&page=5", content: null, ct);
            Assert.Equal(HttpStatusCode.OK, cmdResp.StatusCode);
            var cmdSse = await cmdResp.Content.ReadAsStringAsync(ct);
            Assert.Contains("id=\"regions-orders-closed-content\"", cmdSse);
            Assert.Contains("archived:99:closed:name:5", cmdSse);
            Assert.Equal(beforeLoadHits, (int)loadHitsField.GetValue(loadTracker)!);
            Assert.Equal(1, (int)cmdHitsField.GetValue(cmdTracker)!);
            Assert.Equal("name", cmdTrackerType.GetField("LastSort")!.GetValue(cmdTracker));
            Assert.Equal(5, (int)cmdTrackerType.GetField("LastPage")!.GetValue(cmdTracker)!);

            // Command parameter named __region binds properly without shadowing backing field.
            using var cancelResp = await client.DeleteAsync("/regions/orders/open/item-7/cancel?sort=asc", ct);
            Assert.Equal(HttpStatusCode.OK, cancelResp.StatusCode);
            Assert.Contains("cancelled:item-7:open:asc", await cancelResp.Content.ReadAsStringAsync(ct));

            // Task<Widget> and ValueTask<Widget> [Load] endpoints.
            Assert.Contains("task-ok", await client.GetStringAsync("/regions/async-task", ct));
            Assert.Contains("valuetask-ok:/regions/async-valuetask", await client.GetStringAsync("/regions/async-valuetask", ct));

            // Parameter name isolation (http, ct, route, region).
            using var isoGet = await client.GetAsync("/regions/isolated-params/s1", ct);
            Assert.Equal(HttpStatusCode.OK, isoGet.StatusCode);
            Assert.Contains("iso:s1:GET:2:none", await isoGet.Content.ReadAsStringAsync(ct));

            using var isoPost = await client.PostAsync("/regions/isolated-params/s1/update/north", null, ct);
            Assert.Equal(HttpStatusCode.OK, isoPost.StatusCode);
            Assert.Equal("north:POST", cmdTrackerType.GetField("LastScope")!.GetValue(cmdTracker));

            // Authorization on generated endpoints + AllowAnonymous override.
            using var anonGuarded = await client.GetAsync("/regions/guarded", ct);
            Assert.Equal(HttpStatusCode.Unauthorized, anonGuarded.StatusCode);

            using var nonAdmin = new HttpRequestMessage(HttpMethod.Get, "/regions/guarded");
            nonAdmin.Headers.Add("X-Test-User", "bob");
            using var nonAdminResp = await client.SendAsync(nonAdmin, ct);
            Assert.Equal(HttpStatusCode.Forbidden, nonAdminResp.StatusCode);

            using var adminReq = new HttpRequestMessage(HttpMethod.Get, "/regions/guarded");
            adminReq.Headers.Add("X-Test-User", "boss");
            adminReq.Headers.Add("X-Test-Roles", "admin");
            using var adminResp = await client.SendAsync(adminReq, ct);
            Assert.Equal(HttpStatusCode.OK, adminResp.StatusCode);
            Assert.Contains("secret-load", await adminResp.Content.ReadAsStringAsync(ct));

            using var pingResp = await client.PostAsync("/regions/guarded/ping", null, ct);
            Assert.Equal(HttpStatusCode.OK, pingResp.StatusCode);
            Assert.Contains("pong", await pingResp.Content.ReadAsStringAsync(ct));

            using var anonLoadResp = await client.GetAsync("/regions/anon-load", ct);
            Assert.Equal(HttpStatusCode.OK, anonLoadResp.StatusCode);
            Assert.Contains("public-load", await anonLoadResp.Content.ReadAsStringAsync(ct));
        }
        finally
        {
            await app.StopAsync(ct);
        }
    }

    private sealed class TestAuthHandler(
        Microsoft.Extensions.Options.IOptionsMonitor<Microsoft.AspNetCore.Authentication.AuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        System.Text.Encodings.Web.UrlEncoder encoder)
        : Microsoft.AspNetCore.Authentication.AuthenticationHandler<Microsoft.AspNetCore.Authentication.AuthenticationSchemeOptions>(options, logger, encoder)
    {
        protected override Task<Microsoft.AspNetCore.Authentication.AuthenticateResult> HandleAuthenticateAsync()
        {
            if (!Request.Headers.TryGetValue("X-Test-User", out var user) || string.IsNullOrEmpty(user))
                return Task.FromResult(Microsoft.AspNetCore.Authentication.AuthenticateResult.NoResult());
            var claims = new List<Claim> { new(ClaimTypes.Name, user.ToString()) };
            if (Request.Headers.TryGetValue("X-Test-Roles", out var roles))
                foreach (var role in roles.ToString().Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                    claims.Add(new(ClaimTypes.Role, role));
            var identity = new ClaimsIdentity(claims, Scheme.Name);
            return Task.FromResult(Microsoft.AspNetCore.Authentication.AuthenticateResult.Success(
                new Microsoft.AspNetCore.Authentication.AuthenticationTicket(new ClaimsPrincipal(identity), Scheme.Name)));
        }
    }

    // ---- Design-time generator ----

    [Fact]
    public void DesignTimeGeneratorEmitsIRouteAndMapRoutesStubWhenRequested()
    {
        const string source = """
            namespace DesignDemo;

            [Region("/regions/widget/{Id}")]
            public sealed partial record WidgetRegion(int Id, string? Filter = null) : Region
            {
                public string ExposeKey => Key!.Value;
                private static readonly Signal<string> Title = new("draftTitle");
                private static Signal<bool> Extra { get; } = new("extra");
                private static readonly Signal<string> Local = new("_secret");
                public Expr PingExpr => Actions.Ping();
                public Expr SaveExpr => Actions.Save();
                public Expr ReadExpr => Actions.Read();
                [Command("POST /save")] public Patch Save(string title) => Patch.None;
                [Command("POST /read")] public Patch Read(Signals signals) => Patch.None;
                protected override Widget Placeholder() => Text("...");
                [Load] public Widget Load() => Text("ok");
                [Command("POST /ping")] public Patch Ping() => Replace(Text("pong"));
            }
            """;

        // Without prebuilt GeneratedRoutes and with DesignTimeBuild=false: generates region partial + IRoute URLs, no MapRoutes stub.
        var (normalResult, normalOutput) = RunDesignTime(source, designTimeBuild: false);
        Assert.Empty(normalResult.Diagnostics);
        Assert.Empty(Errors(normalOutput));
        var generatedHints = normalResult.Results.SelectMany(r => r.GeneratedSources).Select(s => s.HintName).ToArray();
        Assert.Contains(generatedHints, h => h.EndsWith(".Region.g.cs", StringComparison.Ordinal));
        Assert.DoesNotContain("Hyper.GeneratedRoutes.g.cs", generatedHints);

        var asm = EmitAssembly(normalOutput);
        var type = asm.GetType("DesignDemo.WidgetRegion", throwOnError: true)!;
        var instance = Activator.CreateInstance(type, 7, "new")!;
        Assert.Equal("regions-widget-7", type.GetProperty("ExposeKey")!.GetValue(instance));
        var ping = (Expr)type.GetProperty("PingExpr")!.GetValue(instance)!;
        Assert.Equal("@hyperRegion(\"regions-widget-7\", \"post\", \"/regions/widget/7/ping?filter=new\", true)", ping.Code);

        var save = (Expr)type.GetProperty("SaveExpr")!.GetValue(instance)!;
        Assert.Contains(@"filterSignals: {include: /^(draftTitle)(\.|$)/}", save.Code);
        var read = (Expr)type.GetProperty("ReadExpr")!.GetValue(instance)!;
        Assert.Contains(@"filterSignals: {include: /^(draftTitle|extra)(\.|$)/}", read.Code);

        // With DesignTimeBuild=true and no prebuild: adds MapRoutes stub.
        var (dtResult, dtOutput) = RunDesignTime(source, designTimeBuild: true);
        Assert.Empty(dtResult.Diagnostics);
        Assert.Empty(Errors(dtOutput));
        Assert.Contains(dtResult.Results.SelectMany(r => r.GeneratedSources), s => s.HintName == "Hyper.GeneratedRoutes.g.cs");

        // When Hyper.Generated.GeneratedRoutes already exists (prebuilt), RegionDesignTimeGenerator bails out cleanly.
        const string prebuilt = """
            namespace Hyper.Generated;
            internal static class GeneratedRoutes
            {
                public static void MapRoutes() { }
            }
            """;
        var (bailResult, _) = RunDesignTime(source, designTimeBuild: true, extraTree: prebuilt);
        var regionGenResult = bailResult.Results[0];
        Assert.Empty(regionGenResult.GeneratedSources);
        Assert.Empty(regionGenResult.Diagnostics);
    }

    [Theory]
    [InlineData("""
        [Route("GET /orders/{scope}")]
        public sealed partial record ExistingRoute(string Scope)
        {
            public static IResult Handle(ExistingRoute r) => Results.Ok();
        }

        [Region("/orders/{id}")]
        public sealed partial record CollidingRegion(int Id) : Region
        {
            protected override Widget Placeholder() => Text("...");
            [Load] public Widget Load() => Text("ok");
        }
        """)]
    [InlineData("""
        [Region("/items/{scope}")]
        public sealed partial record FirstRegion(string Scope) : Region
        {
            protected override Widget Placeholder() => Text("...");
            [Load] public Widget Load() => Text("ok");
        }

        [Region("/items/{id}")]
        public sealed partial record SecondRegion(int Id) : Region
        {
            protected override Widget Placeholder() => Text("...");
            [Load] public Widget Load() => Text("ok");
        }
        """)]
    [InlineData("""
        [Region("/items")]
        public sealed partial record CmdHost : Region
        {
            protected override Widget Placeholder() => Text("...");
            [Load] public Widget Load() => Text("ok");
            [Command("POST /save")] public Patch Save() => Patch.None;
        }

        [Route("POST /items/save")]
        public sealed partial record ExistingPost
        {
            public static IResult Handle(ExistingPost r) => Results.Ok();
        }
        """)]
    public void DesignTimeGeneratorReportsHwr108OnRouteCollisions(string source)
    {
        var (result, output) = RunDesignTime(source);
        var hwr108 = result.Diagnostics.Where(d => d.Id == "HWR108").ToArray();
        var dump = string.Join(" | ", result.Diagnostics.Select(d => $"{d.Id}:{d.GetMessage()}"))
            + " || compErr: " + string.Join(" | ", output.GetDiagnostics(TestContext.Current.CancellationToken).Where(d => d.Severity == DiagnosticSeverity.Error))
            + " || ex: " + string.Join(" | ", result.Results.Select(r => r.Exception?.ToString() ?? "none"));
        Assert.True(hwr108.Length == 1, $"Expected 1 HWR108, got {hwr108.Length}. {dump}");
        Assert.NotEqual(Location.None, hwr108[0].Location);
        Assert.Equal("TestRegions.cs", hwr108[0].Location.GetLineSpan().Path);
    }

    // ---- HWP100 diagnostics with authored location checks ----

    public static TheoryData<string, string, string> InvalidRegionCases() => new()
    {
        { "must-derive-from-region", """
            [Region("/x")]
            public sealed partial record NotARegion; // DIAG
            """, "DIAG" },
        { "must-be-record", """
            [Region("/x")]
            public sealed partial class ClassRegion : Region // DIAG
            {
                protected override string DefaultKey => "x";
                protected override string RefreshUrl => "/x";
                protected override Widget Placeholder() => Text("...");
                protected override Task<Widget> LoadInRequestAsync(HttpContext http, CancellationToken ct) => Task.FromResult(Text("ok"));
                [Load] public Widget Load() => Text("ok");
            }
            """, "DIAG" },
        { "must-be-partial", """
            [Region("/x")]
            public sealed record NonPartialRegion : Region // DIAG
            {
                protected override string DefaultKey => "x";
                protected override string RefreshUrl => "/x";
                protected override Widget Placeholder() => Text("...");
                protected override Task<Widget> LoadInRequestAsync(HttpContext http, CancellationToken ct) => Task.FromResult(Text("ok"));
                [Load] public Widget Load() => Text("ok");
            }
            """, "DIAG" },
        { "cannot-be-nested", """
            public static class Container
            {
                [Region("/x")]
                public sealed partial record NestedRegion : Region // DIAG
                {
                    protected override Widget Placeholder() => Text("...");
                    [Load] public Widget Load() => Text("ok");
                }
            }
            """, "DIAG" },
        { "cannot-be-generic", """
            [Region("/x")]
            public sealed partial record GenericRegion<T> : Region // DIAG
            {
                protected override Widget Placeholder() => Text("...");
                [Load] public Widget Load() => Text("ok");
            }
            """, "DIAG" },
        { "cannot-be-abstract", """
            [Region("/x")]
            public abstract partial record AbstractRegion : Region // DIAG
            {
                protected override Widget Placeholder() => Text("...");
                [Load] public Widget Load() => Text("ok");
            }
            """, "DIAG" },
        { "must-be-accessible", """
            [Region("/x")]
            file sealed partial record FileLocalRegion : Region // DIAG
            {
                protected override Widget Placeholder() => Text("...");
                [Load] public Widget Load() => Text("ok");
            }
            """, "DIAG" },
        { "empty-group", """
            [Region("/x", Group = "   ")]
            public sealed partial record EmptyGroupRegion : Region // DIAG
            {
                protected override Widget Placeholder() => Text("...");
                [Load] public Widget Load() => Text("ok");
            }
            """, "DIAG" },
        { "bad-template", """
            [Region("missing-slash?a=1")]
            public sealed partial record BadTemplateRegion : Region // DIAG
            {
                protected override Widget Placeholder() => Text("...");
                [Load] public Widget Load() => Text("ok");
            }
            """, "DIAG" },
        { "handle-param-forbidden", """
            [Region("/x")]
            public sealed partial record HandleParamRegion(string Handle = "") : Region // DIAG
            {
                protected override Widget Placeholder() => Text("...");
                [Load] public Widget Load() => Text("ok");
            }
            """, "DIAG" },
        { "missing-path-param", """
            [Region("/x/{id}")]
            public sealed partial record MissingPathParamRegion : Region // DIAG
            {
                protected override Widget Placeholder() => Text("...");
                [Load] public Widget Load() => Text("ok");
            }
            """, "DIAG" },
        { "nullable-or-default-path-param", """
            [Region("/x/{id}")]
            public sealed partial record BadPathParamRegion(int id = 1) : Region // DIAG
            {
                protected override Widget Placeholder() => Text("...");
                [Load] public Widget Load() => Text("ok");
            }
            """, "DIAG" },
        { "duplicate-path-param", """
            [Region("/x/{id}/{ID}")]
            public sealed partial record DupPathParamRegion(int id) : Region // DIAG
            {
                protected override Widget Placeholder() => Text("...");
                [Load] public Widget Load() => Text("ok");
            }
            """, "DIAG" },
        { "required-query-param", """
            [Region("/x")]
            public sealed partial record BadQueryParamRegion(int Page) : Region // DIAG
            {
                protected override Widget Placeholder() => Text("...");
                [Load] public Widget Load() => Text("ok");
            }
            """, "DIAG" },
        { "missing-load", """
            [Region("/x")]
            public sealed partial record MissingLoadRegion : Region // DIAG
            {
                protected override Widget Placeholder() => Text("...");
            }
            """, "DIAG" },
        { "multiple-load", """
            [Region("/x")]
            public sealed partial record TwoLoadsRegion : Region
            {
                protected override Widget Placeholder() => Text("...");
                [Load] public Widget One() => Text("1");
                [Load] public Widget Two() => Text("2"); // DIAG
            }
            """, "DIAG" },
        { "static-load", """
            [Region("/x")]
            public sealed partial record StaticLoadRegion : Region
            {
                protected override Widget Placeholder() => Text("...");
                [Load] public static Widget Load() => Text("1"); // DIAG
            }
            """, "DIAG" },
        { "bad-load-return", """
            [Region("/x")]
            public sealed partial record BadLoadReturnRegion : Region
            {
                protected override Widget Placeholder() => Text("...");
                [Load] public string Load() => "nope"; // DIAG
            }
            """, "DIAG" },
        { "load-ref-param", """
            [Region("/x")]
            public sealed partial record RefLoadRegion : Region
            {
                protected override Widget Placeholder() => Text("...");
                [Load] public Widget Load(out int count) { count = 0; return Text("x"); } // DIAG
            }
            """, "DIAG" },
        { "load-httpresponse", """
            [Region("/x")]
            public sealed partial record HttpResponseLoadRegion : Region
            {
                protected override Widget Placeholder() => Text("...");
                [Load] public Widget Load(HttpResponse res) => Text("x"); // DIAG
            }
            """, "DIAG" },
        { "load-signals", """
            [Region("/x")]
            public sealed partial record SignalsLoadRegion : Region
            {
                protected override Widget Placeholder() => Text("...");
                [Load] public Widget Load(Signals signals) => Text("x"); // DIAG
            }
            """, "DIAG" },
        { "command-signal-type-mismatch", """
            [Region("/x")]
            public sealed partial record SignalMismatchRegion : Region
            {
                private static readonly Signal<int> Count = new("count");
                protected override Widget Placeholder() => Text("...");
                [Load] public Widget Load() => Text("x");
                [Command("POST /")] public Patch Go(string count) => Patch.None; // DIAG
            }
            """, "DIAG" },
        { "load-fromquery-attr", """
            [Region("/x")]
            public sealed partial record AttrLoadRegion : Region
            {
                protected override Widget Placeholder() => Text("...");
                [Load] public Widget Load([FromQuery] string? q) => Text("x"); // DIAG
            }
            """, "DIAG" },
        { "load-default-value", """
            [Region("/x")]
            public sealed partial record DefaultLoadRegion : Region
            {
                protected override Widget Placeholder() => Text("...");
                [Load] public Widget Load(bool strict = false) => Text("x"); // DIAG
            }
            """, "DIAG" },
        { "load-query-like-param", """
            [Region("/x")]
            public sealed partial record QueryLikeLoadRegion : Region
            {
                protected override Widget Placeholder() => Text("...");
                [Load] public Widget Load(string sort) => Text("x"); // DIAG
            }
            """, "DIAG" },
        { "static-command", """
            [Region("/x")]
            public sealed partial record StaticCmdRegion : Region
            {
                protected override Widget Placeholder() => Text("...");
                [Load] public Widget Load() => Text("ok");
                [Command("POST /do")] public static Patch Do() => Patch.None; // DIAG
            }
            """, "DIAG" },
        { "bad-command-verb", """
            [Region("/x")]
            public sealed partial record GetCmdRegion : Region
            {
                protected override Widget Placeholder() => Text("...");
                [Load] public Widget Load() => Text("ok");
                [Command("GET /do")] public Patch Do() => Patch.None; // DIAG
            }
            """, "DIAG" },
        { "bad-command-template", """
            [Region("/x/{id}")]
            public sealed partial record DupCmdPlaceholderRegion(int id) : Region
            {
                protected override Widget Placeholder() => Text("...");
                [Load] public Widget Load() => Text("ok");
                [Command("POST /{id}")] public Patch Do(int id) => Patch.None; // DIAG
            }
            """, "DIAG" },
        { "missing-command-param", """
            [Region("/x")]
            public sealed partial record MissingCmdParamRegion : Region
            {
                protected override Widget Placeholder() => Text("...");
                [Load] public Widget Load() => Text("ok");
                [Command("POST /{id}")] public Patch Do() => Patch.None; // DIAG
            }
            """, "DIAG" },
        { "bad-command-route-param", """
            [Region("/x")]
            public sealed partial record DefaultCmdParamRegion : Region
            {
                protected override Widget Placeholder() => Text("...");
                [Load] public Widget Load() => Text("ok");
                [Command("POST /{id}")] public Patch Do(int id = 1) => Patch.None; // DIAG
            }
            """, "DIAG" },
        { "command-ref-param", """
            [Region("/x")]
            public sealed partial record RefCmdParamRegion : Region
            {
                protected override Widget Placeholder() => Text("...");
                [Load] public Widget Load() => Text("ok");
                [Command("POST /do")] public Patch Do(in int x) => Patch.None; // DIAG
            }
            """, "DIAG" },
        { "bad-command-return", """
            [Region("/x")]
            public sealed partial record BadCmdReturnRegion : Region
            {
                protected override Widget Placeholder() => Text("...");
                [Load] public Widget Load() => Text("ok");
                [Command("POST /do")] public Widget Do() => Text("nope"); // DIAG
            }
            """, "DIAG" },
        { "reserved-member-conflict", """
            [Region("/x")]
            public sealed partial record ReservedMemberRegion : Region
            {
                public int DefaultKey { get; } = 0; // DIAG
                protected override Widget Placeholder() => Text("...");
                [Load] public Widget Load() => Text("ok");
            }
            """, "DIAG" },
        { "action-refresh-conflict", """
            [Region("/x")]
            public sealed partial record RefreshCmdConflictRegion : Region
            {
                protected override Widget Placeholder() => Text("...");
                [Load] public Widget Load() => Text("ok");
                [Command("POST /r")] public Patch Refresh() => Patch.None; // DIAG
            }
            """, "DIAG" },
    };

    [Theory]
    [MemberData(nameof(InvalidRegionCases))]
    public void InvalidDeclarationsEmitHwp100AtAuthoredLocation(string caseName, string source, string marker)
    {
        var fullSource = Header + source;
        var expectedLine = fullSource
            .Split('\n')
            .Select((text, index) => (text, index))
            .First(x => x.text.Contains(marker, StringComparison.Ordinal))
            .index;

        var (loweringDiagnostics, _, _, lowered) = RunPrebuild(source);
        Assert.Equal("", lowered);
        var hwp = Assert.Single(loweringDiagnostics, d => d.Id == "HWP100");
        Assert.True(hwp.Location != Location.None, $"{caseName}: expected non-empty location");
        Assert.Equal("TestRegions.cs", hwp.Location.GetLineSpan().Path);
        Assert.Equal(expectedLine, hwp.Location.GetLineSpan().StartLinePosition.Line);

        var (dtResult, _) = RunDesignTime(source);
        var dtHwp = Assert.Single(dtResult.Diagnostics, d => d.Id == "HWP100");
        Assert.True(dtHwp.Location != Location.None, $"{caseName}: expected non-empty design-time location");
        Assert.Equal("TestRegions.cs", dtHwp.Location.GetLineSpan().Path);
        Assert.Equal(expectedLine, dtHwp.Location.GetLineSpan().StartLinePosition.Line);
    }

    [Fact]
    public async Task LoweredLoadUsesReplaceLoadAsyncAndCommandDoesNot()
    {
        const string source = """
            namespace Sample;

            public sealed class FlakyState
            {
                public int Attempts;
            }

            [Region("/regions/flaky")]
            public sealed partial record FlakyRegion : Region
            {
                protected override Widget Placeholder() => Text("...");

                [Load]
                public Task<Widget> Load(FlakyState state, CancellationToken ct)
                {
                    if (Interlocked.Increment(ref state.Attempts) == 1)
                        throw new InvalidOperationException("transient read failure");
                    return Task.FromResult(Text("loaded-after-retry"));
                }

                [Command("POST /save")]
                public Patch Save() => throw new InvalidOperationException("command failed");
            }
            """;

        var ct = TestContext.Current.CancellationToken;
        var (loweringDiagnostics, routeResult, output, lowered) = RunPrebuild(source, emitEndpoints: true);
        Assert.DoesNotContain(loweringDiagnostics, d => d.Severity == DiagnosticSeverity.Error);
        Assert.Empty(routeResult.Diagnostics);
        Assert.Empty(Errors(output));
        Assert.Contains(".ReplaceLoadAsync(", lowered);
        var saveIdx = lowered.IndexOf("internal sealed partial record __SaveRoute", StringComparison.Ordinal);
        Assert.True(saveIdx >= 0);
        var loadIdx = lowered.IndexOf("internal sealed partial record __LoadRoute", StringComparison.Ordinal);
        var saveBlock = loadIdx > saveIdx ? lowered[saveIdx..loadIdx] : lowered[saveIdx..];
        Assert.DoesNotContain("ReplaceLoadAsync", saveBlock);

        var assembly = EmitAssembly(output);
        var flakyStateType = assembly.GetType("Sample.FlakyState", throwOnError: true)!;
        var routesType = assembly.GetType("Hyper.Generated.GeneratedRoutes", throwOnError: true)!;

        var builder = WebApplication.CreateSlimBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddHyper();
        builder.Services.AddSingleton(flakyStateType);
        await using var app = builder.Build();
        routesType.GetMethod("MapRoutes")!.Invoke(null, [(IEndpointRouteBuilder)app, null]);

        await app.StartAsync(ct);
        try
        {
            using var client = new HttpClient { BaseAddress = new Uri(app.Urls.First()) };

            using var firstResp = await client.GetAsync("/regions/flaky", ct);
            Assert.Equal(HttpStatusCode.OK, firstResp.StatusCode);
            Assert.True(firstResp.Headers.TryGetValues("X-Correlation-Id", out var ids));
            var corrId = Assert.Single(ids);
            var firstBody = await firstResp.Content.ReadAsStringAsync(ct);
            Assert.Contains("data-hyper-retry", firstBody);
            Assert.Contains($"Reference: {corrId}", firstBody);
            Assert.DoesNotContain("transient read failure", firstBody);

            using var retryResp = await client.GetAsync("/regions/flaky", ct);
            Assert.Equal(HttpStatusCode.OK, retryResp.StatusCode);
            var retryBody = await retryResp.Content.ReadAsStringAsync(ct);
            Assert.Contains("loaded-after-retry", retryBody);
            Assert.DoesNotContain("data-hyper-retry", retryBody);
        }
        finally
        {
            await app.StopAsync(ct);
        }
    }
}
