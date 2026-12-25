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
            Inside = [("muted", new() { Opacity = 0.5 })],
        };

        var css = Hosts.Services(o => o.AddStyles(style)).Options().Stylesheet;

        Assert.Contains(".hw-s-plate.hw-s-plate{background:linear-gradient(180deg,#000000,#ffffff);box-shadow:inset", css);
        Assert.Contains(".hw-s-plate.hw-s-plate:hover{color:#ff0000;}", css);
        Assert.Contains(".muted .hw-s-plate.hw-s-plate{opacity:0.5;}", css);
        Assert.Contains("@media (max-width:760px){.hw-s-plate.hw-s-plate{display:none;}}", css);
    }

    [Fact]
    public void RegisteringTheSameNameTwiceThrows() =>
        Assert.Throws<InvalidOperationException>(() => Hosts.Services(o =>
        {
            o.AddStyles(new StyleClass("a", new()));
            o.AddStyles(new StyleClass("a", new()));
        }).Options());
}
