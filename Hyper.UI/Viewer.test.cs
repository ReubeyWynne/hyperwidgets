namespace Hyper.Tests;

public sealed class ViewerTests
{
    [Fact]
    public void RegistrationIsOptionalAndIdempotent()
    {
        var options = new HyperOptions();
        Assert.DoesNotContain("data-hyper-viewer", options.Stylesheet);
        var css = options.UseInteractiveViewer().Stylesheet;
        Assert.Contains("data-hyper-viewer", css);
        Assert.Equal(css, options.UseInteractiveViewer().Stylesheet);
        Assert.Throws<ArgumentOutOfRangeException>(() => Widgets.InteractiveViewer("map", "Map", Widgets.Text("X"), maxScale: .5));
    }
}
