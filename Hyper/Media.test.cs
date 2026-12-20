using System.Text;
using Microsoft.AspNetCore.Http;
using static Hyper.Widgets;

namespace Hyper.Tests;

public sealed class MediaTests
{
    [Theory]
    [InlineData(ImageLoading.Auto, "")]
    [InlineData(ImageLoading.Eager, " loading=\"eager\"")]
    [InlineData(ImageLoading.Lazy, " loading=\"lazy\"")]
    public void ImageCapturesAVoidElementWithIntrinsicSizeAndEmptyAlt(ImageLoading loading, string loadingAttr)
    {
        var image = Image(new ImageSource("/image.jpg?a=1&b=2", 800, 600), "", loading, key: "image");
        var shared = PageRenderer.Render(Row(children: [image]), new DefaultHttpContext(), new HashSet<string> { "image" });
        using var output = shared.Out;

        Assert.Equal(
            $"<img id=\"image\" class=\"w\" src=\"/image.jpg?a=1&amp;b=2\" alt=\"\"{loadingAttr} width=\"800\" height=\"600\">",
            Encoding.UTF8.GetString(shared.Captured["image"]));
    }

    [Fact]
    public void PictureCapturesOrderedSourcesAndKeepsModifiersOnItsRoot()
    {
        var picture = Picture(
                new ImageSource("/wide.jpg", 1200, 600, "/wide.jpg 1200w", "100vw"),
                "Look <here> & \"there\"",
                [
                    new PictureSource("/square.avif?v=1&scale=2 480w", Media: "(max-width: 480px)",
                        Type: "image/avif; codecs=\"av01\"", Sizes: "100vw", Width: 480, Height: 480),
                    new PictureSource("/wide.webp 2x", Type: "image/webp"),
                ],
                ImageLoading.Lazy,
                key: "banner")
            .Class("banner")
            .Attr("data-test", "picture only");
        var shared = PageRenderer.Render(Column(children: [picture]), new DefaultHttpContext(), new HashSet<string> { "banner" });
        using var output = shared.Out;

        Assert.Equal(
            """<picture id="banner" class="w banner" data-test="picture only">"""
            + """<source srcset="/square.avif?v=1&amp;scale=2 480w" media="(max-width: 480px)" type="image/avif; codecs=&quot;av01&quot;" sizes="100vw" width="480" height="480">"""
            + """<source srcset="/wide.webp 2x" type="image/webp">"""
            + """<img class="w" src="/wide.jpg" alt="Look &lt;here&gt; &amp; &quot;there&quot;" srcset="/wide.jpg 1200w" sizes="100vw" loading="lazy" width="1200" height="600"></picture>""",
            Encoding.UTF8.GetString(shared.Captured["banner"]));
    }

    [Theory]
    [InlineData(FetchPriority.Auto, "")]
    [InlineData(FetchPriority.High, " fetchpriority=\"high\"")]
    [InlineData(FetchPriority.Low, " fetchpriority=\"low\"")]
    public void ImageAndPictureEmitFetchPriorityWhenNotAuto(FetchPriority priority, string expectedAttr)
    {
        var image = Image(new ImageSource("/hero.jpg", 1200, 800), "Hero", fetchPriority: priority, key: "img");
        var picture = Picture(new ImageSource("/hero.jpg", 1200, 800), "Hero",
            [new PictureSource("/hero.avif", Type: "image/avif")], fetchPriority: priority, key: "pic");

        var shared = PageRenderer.Render(Column(children: [image, picture]), new DefaultHttpContext(), new HashSet<string> { "img", "pic" });
        using var output = shared.Out;

        Assert.Equal(
            $"<img id=\"img\" class=\"w\" src=\"/hero.jpg\" alt=\"Hero\"{expectedAttr} width=\"1200\" height=\"800\">",
            Encoding.UTF8.GetString(shared.Captured["img"]));
        Assert.Contains($"<img class=\"w\" src=\"/hero.jpg\" alt=\"Hero\"{expectedAttr} width=\"1200\" height=\"800\">",
            Encoding.UTF8.GetString(shared.Captured["pic"]));
    }

    [Fact]
    public void HighFetchPriorityRejectsLazyLoading()
    {
        var source = new ImageSource("/hero.jpg", 800, 600);
        Assert.Throws<ArgumentException>(() => Image(source, "", ImageLoading.Lazy, FetchPriority.High));
        Assert.Throws<ArgumentException>(() => Picture(source, "", [new PictureSource("/hero.avif")], ImageLoading.Lazy, FetchPriority.High));
    }

    [Fact]
    public async Task CompiledPictureEscapesNewImageAttributesLikeNormalRendering()
    {
        var page = new MediaSamplePage("/wide.jpg?a=1&b=2 800w", "A < B & \"C\"");
        var expected = await RenderPage(page, Hosts.NoTemplates);
        await RenderPage(new MediaSamplePage("/first.jpg 800w", ""), Hosts.Templates);

        Assert.Equal(expected, await RenderPage(page, Hosts.Templates));
        Assert.Contains("fetchpriority=\"high\"", expected);
        Assert.Equal(1, TemplateEngine.For(typeof(MediaSamplePage)).Usable);
    }

    private static async Task<string> RenderPage(Page page, IServiceProvider services)
    {
        var http = Hosts.Context(services);
        using var body = new MemoryStream();
        http.Response.Body = body;
        await page.ExecuteAsync(http);
        return Encoding.UTF8.GetString(body.ToArray());
    }
}

public sealed partial record MediaSamplePage(string SrcSet, string Alt) : Page
{
    public override string Title => "Media";

    protected override Widget Scaffold() => Picture(
        new ImageSource("/wide.jpg", 800, 600, SrcSet, "100vw"),
        Alt,
        [new PictureSource("/square.avif", Type: "image/avif", Width: 480, Height: 480)],
        fetchPriority: FetchPriority.High);
}
