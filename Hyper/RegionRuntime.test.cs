using System.IO.Pipelines;
using System.Security.Claims;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using static Hyper.Widgets;

namespace Hyper.Tests;

/// <summary>Runtime behaviour of regions: streaming SSR flush, concurrency, lazy load, height parity, authorisation, errors, and patches.</summary>
public sealed partial class RegionRuntimeTests
{
    private sealed record HostPage(Widget Body, bool Stream = true) : Page
    {
        public override string Title => "Region host";
        public override bool? StreamSections => Stream;
        protected override Widget Scaffold() => Body;
    }

    private static IServiceProvider AuthServices(Action<HyperOptions>? configure = null)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddHyper(configure);
        services.AddAuthorization();
        return services.BuildServiceProvider();
    }

    private static ClaimsPrincipal AuthenticatedUser(string name, params string[] roles)
    {
        var claims = new List<Claim> { new(ClaimTypes.Name, name) };
        foreach (var role in roles)
            claims.Add(new(ClaimTypes.Role, role));
        return new ClaimsPrincipal(new ClaimsIdentity(claims, "Test"));
    }

    private static async Task<string> ExecuteToString(IResult result, IServiceProvider? services = null, ClaimsPrincipal? user = null)
    {
        var http = Hosts.Context(services ?? Hosts.Templates);
        if (user is not null) http.User = user;
        var body = new MemoryStream();
        http.Response.Body = body;
        await result.ExecuteAsync(http);
        return Encoding.UTF8.GetString(body.ToArray());
    }

    [GeneratedRegex("""<div\s+id="(?<id>[^"]+)"[^>]*>.*?</div>(?=<script|</body>|\n</body>|\n<template>|$)""", RegexOptions.Singleline)]
    private static partial Regex DivMatch();

    private static string ExtractElement(string html, string id)
    {
        var marker = $"id=\"{id}\"";
        var at = html.IndexOf(marker, StringComparison.Ordinal);
        Assert.True(at >= 0, $"Element '{id}' not found in:{Environment.NewLine}{html}");
        var start = html.LastIndexOf('<', at);
        var depth = 0;
        for (var i = start; i < html.Length; i++)
        {
            if (html.AsSpan(i).StartsWith("<div", StringComparison.Ordinal) &&
                i + 4 < html.Length && !char.IsLetterOrDigit(html[i + 4]))
            {
                depth++;
            }
            else if (html.AsSpan(i).StartsWith("</div>", StringComparison.Ordinal) && --depth == 0)
            {
                return html[start..(i + "</div>".Length)];
            }
        }
        throw new InvalidOperationException($"Unclosed div '{id}'.");
    }

    [Fact]
    public async Task StreamingSsrFlushesPlaceholderBeforeLoadCompletesThenFillsContent()
    {
        var ct = TestContext.Current.CancellationToken;
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        var pipe = new Pipe();
        var http = Hosts.Context(Hosts.Templates);
        http.RequestServices = new ServiceCollection()
            .AddHyper()
            .AddSingleton(new StreamGate(entered, gate))
            .BuildServiceProvider();
        http.Response.Body = pipe.Writer.AsStream();

        var renderTask = new HostPage(Column(children: [
            Text("Shell Header"),
            new StreamingGateRegion(),
        ])).ExecuteAsync(http);

        // Wait until the region [Load] has started, then read flushed bytes from the pipe BEFORE releasing the gate.
        await entered.Task.WaitAsync(ct);

        var collected = new StringBuilder();
        while (!collected.ToString().Contains("Placeholder waiting...", StringComparison.Ordinal))
        {
            var read = await pipe.Reader.ReadAsync(ct);
            collected.Append(Encoding.UTF8.GetString(read.Buffer));
            pipe.Reader.AdvanceTo(read.Buffer.End);
        }

        var shellSoFar = collected.ToString();
        Assert.Contains("Shell Header", shellSoFar);
        var hostEl = ExtractElement(shellSoFar, "regions-stream-gate");
        Assert.Contains("data-hyper-region=\"\"", hostEl);
        Assert.Contains("id=\"regions-stream-gate-content\"", hostEl);
        Assert.DoesNotContain("Loaded after gate", shellSoFar);
        Assert.DoesNotContain("<template", shellSoFar);

        gate.SetResult();
        await renderTask.WaitAsync(ct);
        await pipe.Writer.CompleteAsync();

        while (true)
        {
            var read = await pipe.Reader.ReadAsync(ct);
            collected.Append(Encoding.UTF8.GetString(read.Buffer));
            pipe.Reader.AdvanceTo(read.Buffer.End);
            if (read.IsCompleted) break;
        }

        var full = collected.ToString();
        Assert.Contains("Loaded after gate", full);
        Assert.Contains("<template for=\"regions-stream-gate-content\">", full);
    }

    [Fact]
    public async Task MultipleRegionsLoadConcurrentlyDuringSsr()
    {
        var ct = TestContext.Current.CancellationToken;
        var aEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var bEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        // A waits on bEntered and B waits on aEntered: if execution were sequential, this would deadlock.
        var services = new ServiceCollection()
            .AddHyper()
            .AddSingleton(new ConcurrencyProbe(aEntered, bEntered))
            .BuildServiceProvider();

        var html = await ExecuteToString(
            new HostPage(Column(children: [new ConcurrentRegionA(), new ConcurrentRegionB()])),
            services).WaitAsync(TimeSpan.FromSeconds(5), ct);

        Assert.Contains("concurrent-a-done", html);
        Assert.Contains("concurrent-b-done", html);
    }

    [Fact]
    public async Task LazyRegionReadsItselfWhenItMountsAndSkipsLoadDuringSsr()
    {
        var tracker = new LazyLoadCounter();
        var services = new ServiceCollection()
            .AddHyper()
            .AddSingleton(tracker)
            .BuildServiceProvider();

        var html = await ExecuteToString(
            new HostPage(new LazyRegion("recent", Sort: "newest") { LoadMode = RegionLoad.Lazy }),
            services);

        Assert.Equal(0, tracker.Calls);
        var hostEl = ExtractElement(html, "regions-lazy-recent");
        Assert.Contains("data-hyper-region=\"\"", hostEl);
        Assert.Contains("id=\"regions-lazy-recent-content\"", hostEl);
        Assert.Contains("data-init=\"@hyperRegion(", hostEl);
        Assert.Contains("/regions/lazy/recent?sort=newest", hostEl);
        Assert.Contains("Lazy placeholder", html);
        Assert.DoesNotContain("Lazy content loaded", html);
    }

    [Fact]
    public async Task AutoFixedAndPercentageHeightMatchBetweenSsrAndReplace()
    {
        var http = Hosts.Context(Hosts.Templates);

        await AssertParity(new AutoHeightRegion("auto"), http, expectedHeightStyle: null);
        await AssertParity(new FixedHeightRegion("fixed"), http, expectedHeightStyle: "height:200px");
        await AssertParity(new PercentHeightRegion("pct"), http, expectedHeightStyle: "height:50%");

        static async Task AssertParity(Region region, HttpContext http, string? expectedHeightStyle)
        {
            var ssr = await ExecuteToString(new HostPage(region, Stream: false), http.RequestServices);
            if (expectedHeightStyle is null)
                Assert.DoesNotContain("style=\"height:", ExtractElement(ssr, region.Key!.Value));
            else
                Assert.Contains(expectedHeightStyle, ExtractElement(ssr, region.Key!.Value));

            var contentId = region.Key + "-content";
            var ssrContent = ExtractElement(ssr, contentId);

            var patch = region is AutoHeightRegion a ? a.RenderReplacePatch()
                : region is FixedHeightRegion f ? f.RenderReplacePatch()
                : ((PercentHeightRegion)region).RenderReplacePatch();

            var fragments = await patch.RenderAsync(http.RequestServices);
            var replaceContent = Assert.Single(fragments).Html;
            Assert.Equal(ssrContent, replaceContent);
        }
    }

    [Fact]
    public async Task InfiniteHeightThrowsLayoutException()
    {
        var ex = Assert.Throws<LayoutException>(() =>
            PageRenderer.Render(new InfiniteHeightRegion(), Hosts.Context(Hosts.Templates)));
        Assert.Contains("Height must be finite", ex.Reason);

        var shown = await ExecuteToString(new HostPage(new InfiniteHeightRegion(), Stream: false), AuthServices(o => o.ShowLayoutErrorDetails = true));
        Assert.Contains("Height must be finite", shown);

        var hidden = await ExecuteToString(new HostPage(new InfiniteHeightRegion(), Stream: false), AuthServices());
        Assert.DoesNotContain("Height must be finite", hidden);
        Assert.Contains(PageRenderer.GenericLayoutError, hidden);
    }

    [Fact]
    public async Task OnErrorFallbackAndDefaultErrorRenderInPlace()
    {
        var defaultHtml = await ExecuteToString(new HostPage(new FailingDefaultRegion(), Stream: false));
        var defaultContent = ExtractElement(defaultHtml, "regions-fail-default-content");
        Assert.Contains("This section failed to load.", defaultContent);

        var customHtml = await ExecuteToString(new HostPage(new FailingCustomRegion(), Stream: false));
        var customContent = ExtractElement(customHtml, "regions-fail-custom-content");
        Assert.Contains("Custom error: boom", customContent);
    }

    [Fact]
    public async Task SsrEnforcesAuthorizeAndAllowsAllowAnonymousOverride()
    {
        var services = AuthServices();
        var tracker = new AuthLoadTracker();
        var sp = new ServiceCollection()
            .AddLogging()
            .AddHyper()
            .AddAuthorization()
            .AddSingleton(tracker)
            .BuildServiceProvider();

        // Default OnUnauthorized without authenticated user.
        var unauthHtml = await ExecuteToString(new HostPage(new DefaultAuthRegion(), Stream: false), sp);
        Assert.Equal(0, tracker.Calls);
        Assert.Contains("You do not have access to this section.", unauthHtml);

        // Role check fails for non-admin, succeeds for admin.
        var wrongRoleHtml = await ExecuteToString(
            new HostPage(new CustomAuthRegion(), Stream: false),
            sp,
            AuthenticatedUser("alice", "viewer"));
        Assert.Equal(0, tracker.Calls);
        Assert.Contains("Sign in as admin", wrongRoleHtml);
        Assert.DoesNotContain("Admin secret content", wrongRoleHtml);

        var adminHtml = await ExecuteToString(
            new HostPage(new CustomAuthRegion(), Stream: false),
            sp,
            AuthenticatedUser("alice", "admin"));
        Assert.Equal(1, tracker.Calls);
        Assert.Contains("Admin secret content", adminHtml);

        // [AllowAnonymous] on [Load] overrides class-level [Authorize] during SSR too.
        var anonHtml = await ExecuteToString(new HostPage(new AnonOverrideRegion(), Stream: false), sp);
        Assert.Equal(2, tracker.Calls);
        Assert.Contains("Allowed anonymously", anonHtml);

        // Suppression of unused warning on services variable by asserting default service provider works too.
        var simpleUnauth = await ExecuteToString(new HostPage(new DefaultAuthRegion(), Stream: false), services);
        Assert.Contains("You do not have access to this section.", simpleUnauth);
    }

    [Fact]
    public void RegionKeyAndRefreshValidationThrowExpectedExceptions()
    {
        Assert.Throws<NotSupportedException>(() => new AutoHeightRegion("auto") { Key = "custom" });

        var table = new LazyRegion("open", "date");
        var ex = Assert.Throws<ArgumentException>(() => table.RefreshDifferentScope("closed"));
        Assert.Equal("target", ex.ParamName);
    }

    [Fact]
    public void CommandPatchesExposeAccuratePatchOps()
    {
        var reg = new CommandOpsRegion("inbox");
        var replaceOnly = reg.ReplaceOnly();
        Assert.Equal([new PatchOp(PatchOpKind.Widget, "regions-ops-inbox-content")], replaceOnly.Ops);

        var combined = reg.AppendAndSignal("m1");
        Assert.Equal([
            new PatchOp(PatchOpKind.Widget, "regions-ops-inbox-content"),
            new PatchOp(PatchOpKind.Append, "regions-ops-inbox-list"),
            new PatchOp(PatchOpKind.Signals, "status"),
        ], combined.Ops);
    }
}

internal sealed record StreamGate(TaskCompletionSource Entered, TaskCompletionSource Release);

[Region("/regions/stream-gate")]
internal sealed partial record StreamingGateRegion : Region
{
    protected override Widget Placeholder() => Text("Placeholder waiting...");

    [Load]
    public async Task<Widget> LoadAsync(StreamGate gate)
    {
        gate.Entered.TrySetResult();
        await gate.Release.Task;
        return Text("Loaded after gate");
    }
}

internal sealed record ConcurrencyProbe(TaskCompletionSource AEntered, TaskCompletionSource BEntered);

[Region("/regions/concurrent-a")]
internal sealed partial record ConcurrentRegionA : Region
{
    protected override Widget Placeholder() => Text("waiting-a");

    [Load]
    public async Task<Widget> LoadAsync(ConcurrencyProbe probe)
    {
        probe.AEntered.TrySetResult();
        await probe.BEntered.Task;
        return Text("concurrent-a-done");
    }
}

[Region("/regions/concurrent-b")]
internal sealed partial record ConcurrentRegionB : Region
{
    protected override Widget Placeholder() => Text("waiting-b");

    [Load]
    public async Task<Widget> LoadAsync(ConcurrencyProbe probe)
    {
        probe.BEntered.TrySetResult();
        await probe.AEntered.Task;
        return Text("concurrent-b-done");
    }
}

internal sealed class LazyLoadCounter
{
    public int Calls;
}

[Region("/regions/lazy/{Scope}")]
internal sealed partial record LazyRegion(string Scope, string? Sort = null) : Region
{
    public Expr RefreshDifferentScope(string other) => Actions.Refresh(this with { Scope = other });

    protected override Widget Placeholder() => Text("Lazy placeholder");

    [Load]
    public Widget Load(LazyLoadCounter counter)
    {
        Interlocked.Increment(ref counter.Calls);
        return Text($"Lazy content loaded ({Scope}:{Sort})");
    }
}

[Region("/regions/height-auto/{Id}")]
internal sealed partial record AutoHeightRegion(string Id) : Region
{
    public Patch RenderReplacePatch() => Replace(Load());

    protected override Widget Placeholder() => Text("loading");

    [Load]
    public Widget Load() => Column(children: [Text("Top"), Text("Bottom")]);
}

[Region("/regions/height-fixed/{Id}")]
internal sealed partial record FixedHeightRegion(string Id) : Region
{
    protected override Length? Height => 200;

    public Patch RenderReplacePatch() => Replace(Load());

    protected override Widget Placeholder() => Text("loading");

    [Load]
    public Widget Load() => Column(children: [
        Text("Sticky Header"),
        Expanded(Scroll(Column(children: [Text("Row 1"), Text("Row 2"), Text("Row 3")]))),
    ]);
}

[Region("/regions/height-percent/{Id}")]
internal sealed partial record PercentHeightRegion(string Id) : Region
{
    protected override Length? Height => Length.Percent(50);

    public Patch RenderReplacePatch() => Replace(Load());

    protected override Widget Placeholder() => Text("loading");

    [Load]
    public Widget Load() => Column(children: [
        Expanded(Container(Text("Expanded body"))),
        Text("Footer"),
    ]);
}

[Region("/regions/height-inf")]
internal sealed partial record InfiniteHeightRegion : Region
{
    protected override Length? Height => Length.Infinity;
    protected override Widget Placeholder() => Text("x");
    [Load] public Widget Load() => Text("y");
}

[Region("/regions/fail-default")]
internal sealed partial record FailingDefaultRegion : Region
{
    protected override Widget Placeholder() => Text("...");
    [Load] public Widget Load() => throw new InvalidOperationException("boom");
}

[Region("/regions/fail-custom")]
internal sealed partial record FailingCustomRegion : Region
{
    protected override Length? Height => 120;
    protected override Widget Placeholder() => Text("...");
    protected override Widget? OnError(Exception error) => Text($"Custom error: {error.Message}");
    [Load] public Widget Load() => throw new InvalidOperationException("boom");
}

internal sealed class AuthLoadTracker
{
    public int Calls;
}

[Authorize]
[Region("/regions/auth-default")]
internal sealed partial record DefaultAuthRegion : Region
{
    protected override Widget Placeholder() => Text("...");
    [Load] public Widget Load(AuthLoadTracker tracker)
    {
        Interlocked.Increment(ref tracker.Calls);
        return Text("Protected content");
    }
}

[Authorize(Roles = "admin")]
[Region("/regions/auth-custom")]
internal sealed partial record CustomAuthRegion : Region
{
    protected override Widget Placeholder() => Text("...");
    protected override Widget? OnUnauthorized() => Text("Sign in as admin");

    [Load]
    public Widget Load(AuthLoadTracker tracker)
    {
        Interlocked.Increment(ref tracker.Calls);
        return Text("Admin secret content");
    }
}

[Authorize(Roles = "admin")]
[Region("/regions/auth-anon")]
internal sealed partial record AnonOverrideRegion : Region
{
    protected override Widget Placeholder() => Text("...");

    [AllowAnonymous]
    [Load]
    public Widget Load(AuthLoadTracker tracker)
    {
        Interlocked.Increment(ref tracker.Calls);
        return Text("Allowed anonymously");
    }
}

[Region("/regions/ops/{Scope}")]
internal sealed partial record CommandOpsRegion(string Scope) : Region
{
    private static readonly Signal<string> Status = new("status");

    protected override Widget Placeholder() => Text("...");

    [Load]
    public Widget Load() => Column(key: $"{Key}-list", children: [Text("init")]);

    [Command("POST /replace")]
    public Patch ReplaceOnly() => Replace(Text("replaced"));

    [Command("POST /append/{itemId}")]
    public Patch AppendAndSignal(string itemId) =>
        Replace(Column(key: $"{Key}-list", children: [Text(itemId)]))
        + Patch.Append($"{Key}-list", Text(itemId, key: $"item-{itemId}"))
        + Patch.Signals(Status, itemId);
}

[Region("/regions/signal-params")]
internal sealed partial record SignalParamsRegion : Region
{
    private static readonly Signal<string> Tag = new("tag");
    private static readonly Signal<int> Count = new("count");
    private static readonly Signal<UploadedFile[]> Manifest = new("manifest");

    protected override Widget Placeholder() => Text("...");

    [Load]
    public Widget Load() => Text("form");

    [Command("POST /")]
    public Patch Submit(string tag, int count, UploadedFile[]? manifest) =>
        Replace(Text($"{tag}|{count}|{(manifest is null ? "none" : manifest.Length.ToString())}"));

    [Command("POST /shared")]
    public Patch Shared(Signals signals, string tag) =>
        Replace(Text($"{tag}|{signals.Get(Count)}"));

    [Command("POST /files")]
    public Patch Files(UploadedFile[] manifest) =>
        Patch.Maybe(
            () => manifest.Select(f => f.ReadBytes().Length).Sum(),
            bytes => Replace(Text($"read {bytes}")),
            error => Replace(Text("unreadable")));
}

public sealed class SignalParamsTests
{
    private static async Task<string> Run(string json, Func<Signals, Patch> handle)
    {
        var context = Hosts.Context(Hosts.Templates);
        context.Request.Method = "POST";
        context.Request.Body = new MemoryStream(Encoding.UTF8.GetBytes(json));
        context.Request.ContentLength = context.Request.Body.Length;
        var signals = (await Signals.BindAsync(context))!;
        var body = new MemoryStream();
        context.Response.Body = body;
        await handle(signals).ExecuteAsync(context);
        return Encoding.UTF8.GetString(body.ToArray());
    }

    [Fact]
    public async Task CommandParametersReceiveTheNamedSignals()
    {
        var html = await Run("""{"tag":"v1","count":4,"manifest":[]}""",
            s => SignalParamsRegion.__SubmitRoute.Handle(new(), s));
        Assert.Contains("v1|4|0", html);
    }

    [Fact]
    public async Task MissingSignalsGetEmptyDefaults()
    {
        var html = await Run("{}", s => SignalParamsRegion.__SubmitRoute.Handle(new(), s));
        Assert.Contains("|0|none", html);
    }

    [Fact]
    public async Task AnExplicitSignalsParameterIsSharedWithInjectedOnes()
    {
        var html = await Run("""{"tag":"x","count":9}""", s => SignalParamsRegion.__SharedRoute.Handle(new(), s));
        Assert.Contains("x|9", html);
    }

    [Fact]
    public async Task MaybeRoutesAFailureToTheFallback()
    {
        var bad = await Run("""{"manifest":[{"name":"a","contents":"!!","mime":"text/plain"}]}""",
            s => SignalParamsRegion.__FilesRoute.Handle(new(), s));
        Assert.Contains("unreadable", bad);
        var good = await Run("""{"manifest":[{"name":"a","contents":"aGVsbG8=","mime":"text/plain"}]}""",
            s => SignalParamsRegion.__FilesRoute.Handle(new(), s));
        Assert.Contains("read 5", good);
    }

    [Fact]
    public void MaybeLeavesBuilderBugsAndCancellationAlone()
    {
        Assert.Throws<OperationCanceledException>(() =>
            Patch.Maybe<int>(() => throw new OperationCanceledException(), _ => Patch.None, _ => Patch.None));
        Assert.Throws<InvalidOperationException>(() =>
            Patch.Maybe(() => 1, _ => throw new InvalidOperationException(), _ => Patch.None));
    }
}
