using Hyper;
using Xunit;

namespace Hyper.Tests;

public sealed class BoxStyleTests
{
    [Fact]
    public void StyleClassWritesStatesAndNarrowRules()
    {
        var style = new StyleClass("plate", new BoxStyle
        {
            Background = Paint.Linear(180, new(Color.Hex("#000000")), new(Color.Hex("#ffffff"))),
            Shadows = [new BoxShadow(Color.Hex("#000000"), blur: 2, inset: true)],
        })
        {
            Hover = new() { Color = Color.Hex("#ff0000") },
            Narrow = new() { Display = BoxDisplay.None },
            When = [("muted", new() { Opacity = 0.5 })],
        };

        var css = Hosts.Services(o => o.AddStyles(style)).Options().Stylesheet;

        Assert.Contains(".hw-s-plate.hw-s-plate{background:linear-gradient(180deg,#000000,#ffffff);box-shadow:inset", css);
        Assert.Contains(".hw-s-plate.hw-s-plate:hover{color:#ff0000;}", css);
        Assert.Contains(".hw-s-plate.hw-s-plate.muted{opacity:0.5;}", css);
        Assert.Contains("@media (max-width:760px){.hw-s-plate.hw-s-plate{display:none;}}", css);
    }

    [Fact]
    public void SvgEffectsKeepPlacementOnTheOuterGroup()
    {
        var effect = new StyleClass("effect", new() { TransformBox = TransformBox.FillBox, Origin = OriginPoint.CenterBottom })
        {
            When = [("active", new() { ScaleXY = ((Number)1.18, (Number)0.84), Rotate = -34 })],
        };
        Assert.Equal(".hw-s-effect.hw-s-effect{transform-box:fill-box;transform-origin:center bottom;}"
            + ".hw-s-effect.hw-s-effect.active{scale:1.18 0.84;rotate:-34deg;}", effect.ToCss());
        var html = KitRendering.Html(Widgets.Svg(100, 100, [
            SvgNode.Group([SvgNode.Group([SvgNode.Circle(0, 0, 3)], ("class", "inner")).Styled(effect)], ("transform", "translate(20 30) rotate(45)")),
        ]));
        Assert.Contains("transform=\"translate(20 30) rotate(45)\"", html);
        Assert.Contains("class=\"inner hw-s-effect\"", html);
        Assert.Contains("transform-origin:-24px 0px;", new StyleClass("origin", new() { OriginXY = (Length.Px(-24), Length.Px(0)) }).ToCss());
    }

    [Fact]
    public void AGlowIsAFilterThatTheBrowserAccepts()
    {
        var css = new StyleClass("lit", new() { Glow = [new(Color.Hex("#ffffff"), blur: 9)] }).ToCss();

        Assert.Contains("filter:drop-shadow(0px 0px 9px #ffffff);", css);
        Assert.Throws<ArgumentException>(() =>
            new StyleClass("wide", new() { Glow = [new(Color.Hex("#ffffff"), spread: 1)] }).ToCss());
    }

    [Fact]
    public void RegisteringTheSameNameTwiceThrows() =>
        Assert.Throws<InvalidOperationException>(() => Hosts.Services(o =>
        {
            o.AddStyles(new StyleClass("a", new()));
            o.AddStyles(new StyleClass("a", new()));
        }).Options());

    [Fact]
    public void PartsAndPaintedBoxesStayInsideTheStyledElement()
    {
        var style = new StyleClass("room", new() { HitTest = false })
        {
            Parts = [(Part.Buttons, new() { HitTest = true })],
            After = new() { Position = BoxPosition.Absolute },
        };

        Assert.Equal(
            ".hw-s-room.hw-s-room{pointer-events:none;}"
            + ".hw-s-room.hw-s-room::after{content:'';position:absolute;}"
            + ".hw-s-room :where(button){pointer-events:auto;}",
            style.ToCss());
    }

    [Fact]
    public void ShapesInADrawingTakeStylesAndPicturesTile()
    {
        var ink = new StyleClass("ink", new() { Fill = Color.Hex("#111111"), StrokeWidth = 2 });
        var html = KitRendering.Html(Widgets.Svg(10, 10, [SvgNode.Circle(5, 5, 2, ("class", "dot")).Styled(ink)]));

        Assert.Contains("class=\"dot hw-s-ink\"", html);
        Assert.Contains("fill:#111111;stroke-width:2;", ink.ToCss());
        Assert.Contains("background:url(\"data:x\") 0 0 / 8px 6px repeat;",
            new StyleClass("tile", new() { Background = Paint.Image("data:x", 8, 6) }).ToCss());
        Assert.Throws<ArgumentException>(() => Paint.Image("a\"b", 1, 1));
    }

    [Fact]
    public void APopoverNamesTheControlThatItOpensBeside()
    {
        var button = KitRendering.Html(Widgets.Text("Open").Anchor("star-1"));
        var popover = KitRendering.Html(Widgets.Text("Note").AnchoredTo("star-1", AnchorSide.Above, gap: 12));

        Assert.Contains("--hw-anchor-name:--hw-a-star-1", button);
        Assert.Contains("--hw-anchor-to:--hw-a-star-1", popover);
        Assert.Contains("--hw-anchor-area:block-start", popover);
        Assert.Contains("--hw-anchor-gap:0 0 12px", popover);
    }

    [Fact]
    public void AViewerSaysHowLongAJumpGlides() =>
        Assert.Contains("data-hyper-viewer=\"1,4,,380\"",
            KitRendering.Html(Widgets.InteractiveViewer("v", "Map", Widgets.Text("x"), glide: TimeSpan.FromMilliseconds(380))));

    [Fact]
    public void ADragHandleSetsItsPointerTouchAndSelection()
    {
        var css = new StyleClass("grip", new() { Cursor = BoxCursor.Grab, TouchAction = BoxTouch.None, SelectText = false })
        {
            Pressed = new() { Cursor = BoxCursor.Grabbing },
        }.ToCss();

        Assert.Contains(".hw-s-grip.hw-s-grip{cursor:grab;touch-action:none;user-select:none;}", css);
        Assert.Contains(".hw-s-grip.hw-s-grip:active{cursor:grabbing;}", css);
        Assert.Contains("touch-action:pan-y;", new StyleClass("pan", new() { TouchAction = BoxTouch.PanY }).ToCss());
        Assert.Contains("cursor:pointer;", new StyleClass("tap", new() { Clickable = true }).ToCss());
    }

    [Fact]
    public void StrokedRectanglesAndPolygonsTakeATypedStroke()
    {
        var ink = Color.Hex("#111111");
        var html = KitRendering.Html(Widgets.Svg(20, 20,
        [
            SvgNode.Rect(1, 2, 8, 6, new Stroke(ink, 2, StrokeCap.Round, StrokeJoin.Round), Color.Hex("#eeeeee"), radius: 3),
            SvgNode.Polygon([(0, 0), (4, 0), (2, 3)], new Stroke(ink, 1.5)),
        ]));

        Assert.Contains("<rect x=\"1\" y=\"2\" width=\"8\" height=\"6\" rx=\"3\" stroke=\"#111111\" stroke-width=\"2\" fill=\"#eeeeee\" stroke-linecap=\"round\" stroke-linejoin=\"round\"", html);
        Assert.Contains("<polygon points=\"0,0 4,0 2,3\" stroke=\"#111111\" stroke-width=\"1.5\"", html);
    }

    [Fact]
    public void AShadowTakesThemeTokensForItsOffsetsAndBlur()
    {
        var lift = new LengthToken("tests-lift");
        var blur = new LengthToken("tests-blur");
        var style = new StyleClass("tokened", new BoxStyle
        {
            Shadows = [new BoxShadow(Color.Hex("#102030"), (Length)lift, (Length)lift * 0.5, blur)],
            Background = Paint.Image(new ImageToken("tests-tile"), Length.Px(96), Length.Px(96)),
        });

        var css = Hosts.Services(o => o.AddStyles(style)).Options().Stylesheet;

        Assert.Contains("box-shadow:var(--tests-lift) calc((var(--tests-lift)) * 0.5) var(--tests-blur) 0px #102030", css);
        Assert.Contains("background:var(--tests-tile) 0 0 / 96px 96px repeat", css);
    }
}
