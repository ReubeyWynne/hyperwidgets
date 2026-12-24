namespace Hyper.Nodes;

/// <summary>A native image with intrinsic dimensions and optional responsive candidates.</summary>
internal sealed record Image(ImageSource Source, string Alt) : Widget
{
    public ImageLoading Loading { get; init; }
    public FetchPriority FetchPriority { get; init; }

    protected internal override void RenderCore(RenderContext ctx)
    {
        var el = ctx.FastElement("img", Key, ctx.Layout.Fill((false, false)));
        Write(ref el, Source, Alt, Loading, FetchPriority);
    }

    internal static void Write(ref FastEl el, ImageSource source, string alt, ImageLoading loading, FetchPriority fetchPriority)
    {
        el.Attr("src", source.Src);
        el.Attr("alt", alt);
        if (source.SrcSet is not null) el.Attr("srcset", source.SrcSet);
        if (source.Sizes is not null) el.Attr("sizes", source.Sizes);
        if (loading == ImageLoading.Eager) el.Attr("loading", "eager");
        else if (loading == ImageLoading.Lazy) el.Attr("loading", "lazy");
        if (fetchPriority == FetchPriority.High) el.Attr("fetchpriority", "high");
        else if (fetchPriority == FetchPriority.Low) el.Attr("fetchpriority", "low");
        el.OpenVoid([("width", source.Width), ("height", source.Height)]);
    }
}

/// <summary>A native picture that lists responsive sources before its fallback image.</summary>
internal sealed record Picture(ImageSource Fallback, string Alt, IReadOnlyList<PictureSource> Sources) : Widget
{
    public ImageLoading Loading { get; init; }
    public FetchPriority FetchPriority { get; init; }

    protected internal override void RenderCore(RenderContext ctx)
    {
        var fill = ctx.Layout.Fill((false, false));
        var el = ctx.FastElement("picture", Key, fill);
        el.Open();
        var output = ctx.Out;
        // Sources select the image resource and must not get the widget class, which sets display: flex.
        for (var i = 0; i < Sources.Count; i++)
        {
            var source = Sources[i];
            output.AppendUtf8("<source"u8);
            AppendAttr(output, "srcset", source.SrcSet);
            if (source.Media is not null) AppendAttr(output, "media", source.Media);
            if (source.Type is not null) AppendAttr(output, "type", source.Type);
            if (source.Sizes is not null) AppendAttr(output, "sizes", source.Sizes);
            if (source.Width is { } width) El.AppendIntAttr(output, "width", width);
            if (source.Height is { } height) El.AppendIntAttr(output, "height", height);
            output.Append('>');
        }
        var child = ctx.Child(ctx.Layout.SingleChild(fill));
        var img = child.FastElement("img", null, fill);
        Image.Write(ref img, Fallback, Alt, Loading, FetchPriority);
        el.Close();
    }

    private static void AppendAttr(HtmlBuffer output, string name, string value) =>
        Html.AppendAttr(output.Append(' ').Append(name).AppendUtf8("=\""u8), value).Append('"');
}
