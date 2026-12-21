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

    [Fact]
    public void TheLayerKeepsItsTransformWhenAServerPatchMorphsTheViewer()
    {
        var html = KitRendering.Html(Widgets.InteractiveViewer("map", "Map", Widgets.Text("X")));
        // The plugin owns the camera, so Datastar must keep the layer's style when the server's HTML has none.
        var layer = html[html.IndexOf("hw-viewer-layer", StringComparison.Ordinal)..];
        Assert.Contains("data-preserve-attr=\"style\"", layer);
        Assert.DoesNotContain("data-preserve-attr", html[..html.IndexOf("hw-viewer-layer", StringComparison.Ordinal)]);
    }
}
