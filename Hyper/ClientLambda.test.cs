using System.Text;
using Microsoft.AspNetCore.Http;
using static Hyper.Widgets;

namespace Hyper.Tests;

[SignalName("_camera")]
public sealed class Camera : ClientSignals
{
    public double X { get; set; }
    public double Y { get; set; }
    public double Zoom { get; set; } = 1;
    public bool Dragging { get; set; }
    public int Clicks { get; set; }
}

public sealed class Profile : ClientSignals
{
    public string Name { get; set; } = "";
}

public static partial class TestPlugins
{
    [DatastarAttribute("pan-zoom")]
    public static partial Widget PanZoom(this Widget child, Camera camera, double maxZoom = 2);

    [DatastarAction("zoomTo")]
    public static partial void ZoomTo(Camera camera, double zoom);
}

/// <summary>Lambdas that the generator translates into Datastar expressions.</summary>
public sealed partial class ClientLambdaTests
{
    private static readonly Camera Cam = new();
    private static readonly Profile Me = new();
    private static readonly Signal<string> Search = new("search");

    private string owner = "Zoë";

    private static string Attr(Widget widget, string name)
    {
        var node = Assert.IsType<Nodes.Attributes>(widget);
        return node.Attrs.Single(a => a.Name == name).Value!;
    }

    [Fact]
    public void SignalsAndEventsTranslate()
    {
        var widget = Text("Map").On(Events.PointerDown, e => { Cam.Dragging = true; Cam.X = e.ClientX; });
        Assert.Equal("$_camera.dragging = true; $_camera.x = evt.clientX", Attr(widget, "data-on:pointerdown"));
    }

    [Fact]
    public void ModifiersAndValueLambdasTranslate()
    {
        var widget = Text("Map")
            .On(Events.PointerUp, () => Cam.Dragging = false, EventModifiers.Window)
            .Show(() => !Cam.Dragging && Cam.Zoom >= 0.5)
            .ClassWhen("busy", () => Cam.Clicks % 2 == 1);
        Assert.Equal("$_camera.dragging = false", Attr(widget, "data-on:pointerup__window"));
        Assert.Equal("(!$_camera.dragging) && ($_camera.zoom >= 0.5)", Attr(widget, "data-show"));
        Assert.Equal("($_camera.clicks % 2) === 1", Attr(widget, "data-class:busy"));
    }

    [Fact]
    public void ServerValuesBecomeJsonLiterals()
    {
        var name = "x\" + alert(1) + \"@post('/evil')";
        var widget = Text("x").On(Events.Click, () => Me.Name = name);
        Assert.Equal("$profile.name = \"x\\u0022 \\u002B alert(1) \\u002B \\u0022\\u0040post(\\u0027/evil\\u0027)\"", Attr(widget, "data-on:click"));
    }

    [Fact]
    public void ServerValuesInOneStringBecomeOneLiteral()
    {
        var count = 3;
        var widget = Text("x").On(Events.Click, () => Post($"/owners/{owner}/items/{count}"));
        Assert.Equal("@post(\"/owners/Zo\\u00EB/items/3\", {retry: 'never', retryMaxCount: 0, filterSignals: {include: /(?!)/}})", Attr(widget, "data-on:click"));
    }

    [Fact]
    public void ATranslatedStreamMatchesListen()
    {
        var id = 3;
        var widget = Text("x").Init(() => Listen($"/imports/{id}/progress"));
        Assert.Equal(Listen("/imports/3/progress").Code, Attr(widget, "data-init"));
    }

    [Fact]
    public void ATranslatedStreamMatchesListenWithReopen()
    {
        var id = 3;
        var expected = Listen("/imports/3/progress", reopen: true).Code;
        Assert.Equal("@get(\"/imports/3/progress\", {requestCancellation: 'cleanup', retry: 'always', retryMaxCount: Infinity, retryInterval: 500 + Math.random() * 1000})", expected);
        Assert.Equal(expected, Attr(Text("x").Init(() => Listen($"/imports/{id}/progress", reopen: true)), "data-init"));
        Assert.Equal(expected, Attr(Text("x").Init(() => Listen(reopen: true, url: $"/imports/{id}/progress")), "data-init"));
        Assert.Equal(expected, Attr(Text("x").Init(() => Listen($"/imports/{id}/progress", true)), "data-init"));
        Assert.Equal(Listen("/imports/3/progress").Code, Attr(Text("x").Init(() => Listen($"/imports/{id}/progress", reopen: false)), "data-init"));
    }

    [Fact]
    public void LambdasInsideQueriesReadTheirOwnVariables()
    {
        var tags = new[] { "ASH", "TID" };
        var buttons = tags.Select(tag => Text(tag).ClassWhen("selected", () => Me.Name == tag + "!")).ToList();
        Assert.Equal("$profile.name === \"ASH!\"", Attr(buttons[0], "data-class:selected"));
        Assert.Equal("$profile.name === \"TID!\"", Attr(buttons[1], "data-class:selected"));
    }

    [Fact]
    public void JsTurnsALambdaIntoAnExpr()
    {
        Expr action = Js(() => Search.Value = owner);
        Assert.Equal("$search = \"Zo\\u00EB\"", action.Code);
    }

    [Fact]
    public void InterpolationFormatsAndSignalValuesTranslate()
    {
        var widget = Text(() => $"{Search.Value.ToUpper()} at {Cam.Zoom:F1}x");
        var html = Render(widget);
        Assert.Contains("data-text=\"&quot;&quot; + $search.toUpperCase() + &quot; at &quot; + $_camera.zoom.toFixed(1) + &quot;x&quot;\"", html);
    }

    [Fact]
    public void ConditionalAccessIfStatementsAndIntegerDivisionTranslate()
    {
        var widget = Text("x").On(Events.Click, e =>
        {
            if (e.Target.Closest(".town") != null) Cam.Clicks = Cam.Clicks / 2;
            else Cam.Clicks++;
        });
        Assert.Equal("(evt.target.closest(\".town\") != null) ? ($_camera.clicks = Math.trunc($_camera.clicks / 2)) : ($_camera.clicks++)",
            Attr(widget, "data-on:click"));
        var data = Text("x").On(Events.Click, e => Post("/towns/" + e.Target.Closest(".town")?.Dataset["town"]));
        Assert.Equal("@post(\"/towns/\" + evt.target.closest(\".town\")?.dataset[\"town\"], {retry: 'never', retryMaxCount: 0, filterSignals: {include: /(?!)/}})", Attr(data, "data-on:click"));
    }

    [Fact]
    public void StylesAndCssHelpersTranslate()
    {
        var widget = Text("x").Style(() => new() { Transform = Css.Translate(Cam.X, Cam.Y) + " " + Css.Scale(Cam.Zoom), Opacity = Cam.Dragging ? 0.6 : 1 });
        Assert.Equal("{transform: (('translate(' + $_camera.x + 'px, ' + $_camera.y + 'px)') + \" \") + ('scale(' + $_camera.zoom + ')'), opacity: $_camera.dragging ? 0.6 : 1}",
            Attr(widget, "data-style"));
    }

    [Fact]
    public void CssHelpersAddTheirArgumentsBeforeJoiningThem()
    {
        // Without parentheses, 'translate(' + 10 + $_camera.x would join the digits instead of adding them.
        var offset = 10.0;
        var widget = Text("x").Style(() => new() { Transform = Css.Translate(offset + Cam.X, Cam.Y * 2) });
        Assert.Equal("{transform: 'translate(' + (10 + $_camera.x) + 'px, ' + ($_camera.y * 2) + 'px)'}", Attr(widget, "data-style"));
    }

    [Fact]
    public void PluginsTakeSignalGroupsByName()
    {
        Assert.Equal("{\"camera\":\"_camera\",\"maxZoom\":2}", Attr(Text("x").PanZoom(Cam), "data-pan-zoom"));
        var widget = Text("x").On(Events.DoubleClick, () => TestPlugins.ZoomTo(Cam, Cam.Zoom * 2));
        Assert.Equal("@zoomTo(\"_camera\", $_camera.zoom * 2)", Attr(widget, "data-on:dblclick"));
        Assert.Throws<InvalidOperationException>(() => TestPlugins.ZoomTo(Cam, 1));
    }

    [Fact]
    public void SignalGroupsDeclareTheirInitialValues()
    {
        var widget = Text("x").Signals(new Camera { Zoom = 0.9 }, ifMissing: true);
        Assert.Equal("{\"x\":0,\"y\":0,\"zoom\":0.9,\"dragging\":false,\"clicks\":0}", Attr(widget, "data-signals:_camera__ifmissing"));
        Assert.Equal("{\"name\":\"Bo\"}", Attr(Text("x").Signals(new Profile { Name = "Bo" }), "data-signals:profile"));
        Assert.Equal("\"\"", Attr(Text("x").Signals(new Signal<string>("siteQuery"), "", ifMissing: true), "data-signals:site-query__ifmissing"));
        Assert.Equal("true", Attr(Text("x").Signals(new Signal<bool>("showDone"), true), "data-signals:show-done"));
    }

    private static string Render(Widget widget)
    {
        var http = new DefaultHttpContext();
        var body = new MemoryStream();
        http.Response.Body = body;
        new WidgetPage(widget).ExecuteAsync(http).GetAwaiter().GetResult();
        return Encoding.UTF8.GetString(body.ToArray());
    }

    private sealed record WidgetPage(Widget Body) : Page
    {
        public override string Title => "Widget";
        protected override Widget Scaffold() => Body;
    }
}
