using System.Reflection;
using Hyper.Generators;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using static Hyper.Widgets;

namespace Hyper.Tests;

/// <summary><see cref="Send(IRoute, bool, bool)"/> inside and outside translated lambdas.</summary>
public sealed partial class RouteClientTests
{
    private static string Attr(Widget widget, string name) =>
        Assert.IsType<Nodes.Attributes>(widget).Attrs.Single(a => a.Name == name).Value!;

    [Theory]
    [InlineData("GET", "@get(\"/todos/5/toggle\")")]
    [InlineData("POST", "@post(\"/todos/5/toggle\", {retry: 'never', retryMaxCount: 0})")]
    [InlineData("PUT", "@put(\"/todos/5/toggle\", {retry: 'never', retryMaxCount: 0})")]
    [InlineData("PATCH", "@patch(\"/todos/5/toggle\", {retry: 'never', retryMaxCount: 0})")]
    [InlineData("DELETE", "@delete(\"/todos/5/toggle\", {retry: 'never', retryMaxCount: 0})")]
    [InlineData("delete", "@delete(\"/todos/5/toggle\", {retry: 'never', retryMaxCount: 0})")]
    public void SendUsesTheVerbOfTheRoute(string method, string code) =>
        Assert.Equal(code, Send(new TestRoute(method, "/todos/5/toggle")).Code);

    [Fact]
    public void SendWritesTheCloseWhenRemovedOptionsForAnyVerb()
    {
        Assert.Equal(Get("/castle/live", closeWhenRemoved: true).Code, Send(new TestRoute("GET", "/castle/live"), closeWhenRemoved: true).Code);
        Assert.Equal("@post(\"/x\", {requestCancellation: 'cleanup', retry: 'never', retryMaxCount: 0})", Send(new TestRoute("POST", "/x"), true).Code);
    }

    [Fact]
    public void OnlyAGetRouteCanBeKeptOpen()
    {
        var live = new TestRoute("GET", "/castle/live");
        var write = new TestRoute("POST", "/x");
        Assert.Equal(Get("/castle/live", keepOpen: true).Code, Send(live, keepOpen: true).Code);
        Assert.Equal(Get("/castle/live", keepOpen: true).Code, Attr(Text("x").Init(() => Send(live, keepOpen: true)), "data-init"));
        Assert.Throws<InvalidOperationException>(() => Send(write, keepOpen: true));
        Assert.Throws<InvalidOperationException>(() => Attr(Text("x").Init(() => Send(write, keepOpen: true)), "data-init"));
    }

    [Fact]
    public void SendRejectsAnUnknownVerb() =>
        Assert.Throws<InvalidOperationException>(() => Send(new TestRoute("TRACE", "/x")));

    [Fact]
    public void LinkUsesTheRouteUrl()
    {
        var route = new TestRoute("GET", "/play/abc");
        Assert.Equivalent(Link("/play/abc", Text("Play"), "go"), Link(route, Text("Play"), "go"));
        Assert.Equivalent(InlineLink("/play/abc", "Play"), InlineLink(route, "Play"));
    }

    [Fact]
    public void ARouteInAHandlerLambdaUsesItsOwnVerb()
    {
        var route = new TestRoute("POST", "/todos/5/toggle");
        var widget = Text("x").On(Events.Click, () => Send(route));
        Assert.Equal(Post("/todos/5/toggle").Code, Attr(widget, "data-on:click"));
    }

    [Theory]
    [InlineData("PATCH", "@patch(\"/a/1\", {retry: 'never', retryMaxCount: 0})")]
    [InlineData("PUT", "@put(\"/a/1\", {retry: 'never', retryMaxCount: 0})")]
    [InlineData("DELETE", "@delete(\"/a/1\", {retry: 'never', retryMaxCount: 0})")]
    public void PatchPutAndDeleteRoutesTranslate(string method, string code)
    {
        var route = new TestRoute(method, "/a/1");
        var widget = Text("x").On(Events.Click, () => Send(route));
        Assert.Equal(code, Attr(widget, "data-on:click"));
    }

    [Fact]
    public void ARouteInALambdaKeepsTheCloseWhenRemovedRule()
    {
        var route = new TestRoute("GET", "/castle/live");
        var widget = Text("x").Init(() => Send(route, closeWhenRemoved: true));
        Assert.Equal(Get("/castle/live", closeWhenRemoved: true).Code, Attr(widget, "data-init"));
        var plain = Text("x").Init(() => Send(route, closeWhenRemoved: false));
        Assert.Equal(Get("/castle/live").Code, Attr(plain, "data-init"));
        var stream = new TestRoute("PATCH", "/s");
        var other = Text("x").Init(() => Send(stream, true));
        Assert.Equal("@patch(\"/s\", {requestCancellation: 'cleanup', retry: 'never', retryMaxCount: 0})", Attr(other, "data-init"));
    }

    [Fact]
    public void ARouteAndAStringUrlWorkInOneLambda()
    {
        var route = new TestRoute("DELETE", "/a/1");
        var widget = Text("x").On(Events.Click, () => { Send(route); Get("/b"); Post("/c"); });
        Assert.Equal("@delete(\"/a/1\", {retry: 'never', retryMaxCount: 0}); @get(\"/b\"); @post(\"/c\", {retry: 'never', retryMaxCount: 0})", Attr(widget, "data-on:click"));
    }

    [Fact]
    public void ARouteUrlIsWrittenAsAJsonString()
    {
        var route = new TestRoute("DELETE", "/x?q=\"@post('/evil')");
        var widget = Text("x").On(Events.Click, () => Send(route));
        Assert.Equal("@delete(\"/x?q=\\u0022\\u0040post(\\u0027/evil\\u0027)\", {retry: 'never', retryMaxCount: 0})", Attr(widget, "data-on:click"));
    }

    [Theory]
    [InlineData("post(1);alert")]
    [InlineData("")]
    [InlineData("TRACE")]
    public void AnUnknownVerbInALambdaThrowsAndEmitsNothing(string method)
    {
        var route = new TestRoute(method, "/x");
        Widget? widget = null;
        var error = Assert.Throws<InvalidOperationException>(() => widget = Text("x").On(Events.Click, () => Send(route)));
        Assert.Null(widget);
        Assert.Contains("GET, POST, PUT, PATCH or DELETE", error.Message);
    }
}

/// <summary>
/// Runs the route generator and the client generator in one driver. They run side by side, so the client generator never
/// sees the <see cref="IRoute"/> implementation that the route generator adds to a <c>[Route]</c> record.
/// </summary>
public sealed class RouteClientGeneratorTests
{
    private const string Header = """
        global using System;
        global using Hyper;
        global using static Hyper.Widgets;
        using Microsoft.AspNetCore.Http;

        """;

    private static readonly CSharpParseOptions Parse = new CSharpParseOptions(LanguageVersion.Latest)
        .WithFeatures([new("InterceptorsNamespaces", "Hyper.Generated")]);

    private static readonly MetadataReference[] References =
        ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
            .Split(Path.PathSeparator)
            .Append(typeof(Widget).Assembly.Location)
            .Distinct()
            .Select(p => (MetadataReference)MetadataReference.CreateFromFile(p))
            .ToArray();

    private static int assemblies;

    private static (GeneratorDriverRunResult Result, Compilation Output) Run(string source)
    {
        var compilation = CSharpCompilation.Create(
            "RouteClient" + Interlocked.Increment(ref assemblies),
            [CSharpSyntaxTree.ParseText(Header + source, Parse)],
            References,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));
        var driver = CSharpGeneratorDriver
            .Create([new RouteGenerator().AsSourceGenerator(), new ClientGenerator().AsSourceGenerator()], parseOptions: Parse)
            .RunGeneratorsAndUpdateCompilation(compilation, out var output, out _, TestContext.Current.CancellationToken);
        return (driver.GetRunResult(), output);
    }

    private static Assembly Load(string source)
    {
        var (result, output) = Run(source);
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity == DiagnosticSeverity.Error);
        var errors = output.GetDiagnostics(TestContext.Current.CancellationToken).Where(d => d.Severity == DiagnosticSeverity.Error).ToArray();
        Assert.Empty(errors);
        using var stream = new MemoryStream();
        var emit = output.Emit(stream, cancellationToken: TestContext.Current.CancellationToken);
        Assert.True(emit.Success, string.Join("\n", emit.Diagnostics));
        return Assembly.Load(stream.ToArray());
    }

    private static string Attr(Widget widget, string name) =>
        Assert.IsType<Nodes.Attributes>(widget).Attrs.Single(a => a.Name == name).Value!;

    private static Widget Build(Assembly assembly, string type, string method, params object?[] args)
    {
        var t = assembly.GetType(type)!;
        var instance = t.GetConstructors().Any(c => c.GetParameters().Length == 0) ? Activator.CreateInstance(t) : null;
        return (Widget)t.GetMethod(method, BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static)!.Invoke(instance, args)!;
    }

    [Fact]
    public void ARouteRecordWithoutIRouteTranslatesInALambda()
    {
        var assembly = Load("""
            public partial class Board
            {
                [Route("POST /todos/{Id}/toggle")]
                public partial record Toggle(int Id) { public static IResult Handle(Toggle t) => Results.Ok(); }

                [Route("PATCH /todos/{Id}")]
                public partial record Rename(int Id, string? Name = null) { public static IResult Handle(Rename r) => Results.Ok(); }

                [Route("GET /todos/live")]
                public partial record Live { public static IResult Handle(Live r) => Results.Ok(); }

                public static Widget Direct() => Text("x").On(Events.Click, () => Send(new Toggle(5)));
                public static Widget Captured(int id)
                {
                    var route = new Rename(id, "a b");
                    return Text("x").On(Events.Click, () => Send(route));
                }
                public static Widget Stream() => Text("x").Init(() => Send(new Live(), closeWhenRemoved: true));
                public static Widget Page() => Text("x").Init(() => Send(new Live(), keepOpen: true));
                public static Widget Mixed() => Text("x").On(Events.Click, () => { Send(new Toggle(1)); Post("/b"); });
            }
            """);
        Assert.Equal("@post(\"/todos/5/toggle\", {retry: 'never', retryMaxCount: 0})", Attr(Build(assembly, "Board", "Direct"), "data-on:click"));
        Assert.Equal("@patch(\"/todos/7?name=a%20b\", {retry: 'never', retryMaxCount: 0})", Attr(Build(assembly, "Board", "Captured", 7), "data-on:click"));
        Assert.Equal("@get(\"/todos/live\", {requestCancellation: 'cleanup'})", Attr(Build(assembly, "Board", "Stream"), "data-init"));
        Assert.Equal(Get("/todos/live", keepOpen: true).Code, Attr(Build(assembly, "Board", "Page"), "data-init"));
        Assert.Equal("@post(\"/todos/1/toggle\", {retry: 'never', retryMaxCount: 0}); @post(\"/b\", {retry: 'never', retryMaxCount: 0})", Attr(Build(assembly, "Board", "Mixed"), "data-on:click"));
    }

    [Fact]
    public void NestedRoutesAndRoutePropertiesTranslate()
    {
        var assembly = Load("""
            namespace Demo.App;

            public partial class Outer
            {
                public partial class Inner
                {
                    [Route("DELETE /items/{Id}")]
                    public partial record Remove(int Id) { public static IResult Handle(Remove r) => Results.Ok(); }

                    public static Widget Nested() => Text("x").On(Events.Click, () => Send(new Remove(3)));
                }
            }

            public partial class Card
            {
                public required Outer.Inner.Remove Action { get; init; }
                public Widget Build() => Text("x").On(Events.Click, () => Send(Action));
                public static Widget Make() => new Card { Action = new Outer.Inner.Remove(9) }.Build();
            }
            """);
        Assert.Equal("@delete(\"/items/3\", {retry: 'never', retryMaxCount: 0})", Attr(Build(assembly, "Demo.App.Outer+Inner", "Nested"), "data-on:click"));
        Assert.Equal("@delete(\"/items/9\", {retry: 'never', retryMaxCount: 0})", Attr(Build(assembly, "Demo.App.Card", "Make"), "data-on:click"));
    }

    [Fact]
    public void ACallThatCanNotBeBoundInATranslatedLambdaIsAnError()
    {
        var (result, _) = Run("""
            public partial class Board
            {
                public static Widget Broken() => Text("x").On(Events.Click, () => Send(new Missing(5)));
            }
            """);
        Assert.Contains(result.Diagnostics, d => d.Id == "HW0002" && d.GetMessage().Contains("Send"));
    }
}
