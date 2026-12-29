using Hyper;
using Xunit;
using static Hyper.Widgets;

namespace Hyper.Tests;

/// <summary><see cref="SignalFilter"/> on requests, outside and inside translated lambdas.</summary>
public sealed partial class SignalFilterTests
{
    private const string Sends = "filterSignals: {include: /^(query|panel_left)(\\.|$)/}";

    private static readonly Signal<string> Query = new("query");

    private sealed class Panel : ClientSignals { public int Count { get; set; } }

    private static string Attr(Widget widget, string name) =>
        Assert.IsType<Nodes.Attributes>(widget).Attrs.Single(a => a.Name == name).Value!;

    private static SignalFilter Named => SignalFilter.Only(Query, new Panel { InstanceKey = "left" });

    [Fact]
    public void AGetSendsNoSignalsUnlessTheCallNamesThem()
    {
        var route = new TestRoute("GET", "/search");
        Assert.Equal("@get(\"/search\", {filterSignals: {include: /(?!)/}})", Call(route).Code);
        Assert.Equal($"@get(\"/search\", {{{Sends}}})", Call(route, Named).Code);
        Assert.Equal("@get(\"/search\")", Call(route, SignalFilter.All).Code);
        Assert.Equal($"@get(\"/search\", {{{Sends}}})", Get("/search", Named).Code);
    }

    [Fact]
    public void AWriteSendsNoSignalsUnlessTheCallNamesThem()
    {
        var route = new TestRoute("POST", "/save");
        Assert.Equal("@post(\"/save\", {retry: 'never', retryMaxCount: 0, filterSignals: {include: /(?!)/}})", Call(route).Code);
        Assert.Equal("@post(\"/save\", {retry: 'never', retryMaxCount: 0})", Call(route, SignalFilter.All).Code);
        Assert.Equal($"@post(\"/save\", {{retry: 'never', retryMaxCount: 0, {Sends}}})", Call(route, Named).Code);
        Assert.Equal($"@post(\"/save\", {{retry: 'never', retryMaxCount: 0, {Sends}}})", Post("/save", Named).Code);
    }

    [Fact]
    public void AStreamAddsTheFilterToItsOptions()
    {
        var route = new TestRoute("GET", "/live");
        Assert.Equal($"@get(\"/live\", {{requestCancellation: 'cleanup', {Sends}}})", Listen(route, Named).Code);
    }

    [Fact]
    public void ASignalThatStaysInTheBrowserCannotBeSent() =>
        Assert.Throws<ArgumentException>(() => SignalFilter.Only(new Signal<string>("_draft")));

    [Fact]
    public void ATranslatedLambdaWritesTheSameTextAsTheDirectCall()
    {
        var get = new TestRoute("GET", "/search");
        var post = new TestRoute("POST", "/save");
        var widget = Text("x").On(Events.Click, () =>
        {
            Call(get, Named);
            Call(post, Named);
            Get("/search", Named);
            Listen(get, Named);
        });
        var expected = string.Join("; ", Call(get, Named).Code, Call(post, Named).Code, Get("/search", Named).Code, Listen(get, Named).Code);
        Assert.Equal(expected, Attr(widget, "data-on:click"));
    }
}
