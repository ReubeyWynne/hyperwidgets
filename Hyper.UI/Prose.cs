using Hyper.UI.Nodes;
using static Hyper.Widgets;

namespace Hyper.UI;

public static partial class Kit
{
    public static Widget Prose(Widget child, Key? key = null) =>
        Container(child: child, key: key).Attr("data-hw", "prose");

    public static Widget CodeBlock(Widget code, string copyText, string? language = null, bool showCopy = true,
        string? title = null, Key? key = null) =>
        new CodeBlockWidget(code, copyText, language, showCopy, title, key);

    private sealed record CodeBlockWidget(Widget Code, string CopyText, string? Language, bool ShowCopy, string? Title,
        Key? ElementKey) : Widget
    {
        protected override (bool Width, bool Height) Expands(RenderContext ctx) => (true, false);

        protected override void RenderCore(RenderContext ctx)
        {
            var wrap = ctx.Element("div", ElementKey, ctx.Layout.Fill(Expands(ctx)))
                .Attr("data-hw", "code-block");
            wrap.Open();

            if (ShowCopy || !string.IsNullOrWhiteSpace(Title) || !string.IsNullOrWhiteSpace(Language))
            {
                var barCtx = ctx.Child(new LayoutContext { BoundedWidth = true, TightWidth = true, BoundedHeight = false });
                var bar = barCtx.Element("div", null, (true, false)).Attr("data-hw-part", "code-block-toolbar");
                bar.Open();
                var rowCtx = barCtx.Child(new LayoutContext { Parent = ParentKind.FlexRow, BoundedWidth = false, BoundedHeight = false });
                var meta = rowCtx.Element("div", null, (false, false)).Attr("data-hw-part", "code-block-meta");
                meta.Open();
                if (!string.IsNullOrWhiteSpace(Title))
                    RenderChild(Text(Title).Attr("data-hw-part", "code-block-title"), rowCtx);
                if (!string.IsNullOrWhiteSpace(Language))
                    RenderChild(Text(Language).Attr("data-hw-part", "code-block-language"), rowCtx);
                meta.Close();

                if (ShowCopy)
                {
                    var button = rowCtx.Element("button", null, (false, false)).Attr("data-hw-part", "code-block-copy")
                        .Attr("type", "button").Attr("data-copy", CopyText).Attr("data-copy-success", "Copied");
                    button.Open();
                    RenderChild(Text("Copy").Attr("data-copy-label", ""), rowCtx);
                    button.Close();
                    var live = rowCtx.Element("span", null, (false, false)).Attr("aria-live", "polite");
                    live.Open();
                    live.Close();
                }
                bar.Close();
            }

            var preCtx = ctx.Child(new LayoutContext { BoundedWidth = true, TightWidth = true, BoundedHeight = false });
            var pre = preCtx.Element("pre", null, (true, false)).Attr("data-hw-part", "code-block-pre");
            pre.Open();
            var codeCtx = preCtx.Child(new LayoutContext { BoundedWidth = false, BoundedHeight = false });
            var codeEl = codeCtx.Element("code", null, (false, false)).Attr("data-hw-part", "code-block-code");
            if (!string.IsNullOrWhiteSpace(Language)) codeEl.Attr("data-lang", Language);
            codeEl.Open();
            RenderChild(Code, codeCtx);
            codeEl.Close();
            pre.Close();
            wrap.Close();
        }
    }
}
