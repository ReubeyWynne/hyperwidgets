using Hyper.Nodes;

namespace Hyper;

internal static class Skeleton
{
    public static Widget Create(Widget source, Func<Widget, Widget?>? fallback)
    {
        ArgumentNullException.ThrowIfNull(source);
        return Project(source, fallback).Attr("aria-hidden", "true").Attr("inert");
    }

    private static Widget Project(Widget source, Func<Widget, Widget?>? fallback)
    {
        return Copy(source);

        Widget? Optional(Widget? child) => child is null ? null : Copy(child);
        Widget?[] Many(IReadOnlyList<Widget?> children) => [.. children.Select(Optional)];

        Widget Copy(Widget node) => node switch
        {
            Component c => Copy(c.BuildFor()),
            Attributes a => Copy(a.Child),
            Nodes.Theme t => Copy(t.Child),
            CustomProperty p => Copy(p.Child),
            Link l => Copy(l.Child),
            Deferred d => Copy(d.Placeholder),
            Box b => b with { Key = null, Tag = default, Color = null, Child = Optional(b.Child) },
            ConstrainedBox b => b with { Key = null, Child = Optional(b.Child) },
            Align a => a with { Key = null, Child = Copy(a.Child) },
            Positioned p => p with { Key = null, Child = Copy(p.Child) },
            Scroll s => s with { Key = null, Child = Copy(s.Child) },
            Expanded e => e with { Key = null, Child = Copy(e.Child) },
            Flexible f => f with { Key = null, Child = Copy(f.Child) },
            Flex f => f with { Key = null, Tag = default, Children = Many(f.Children) },
            Stack s => s with { Key = null, Children = Many(s.Children) },
            Wrap w => w with { Key = null, Children = Many(w.Children) },
            AutoGrid g => g with { Key = null, Children = Many(g.Children) },
            Split s => s with { Key = null, Primary = Copy(s.Primary), Secondary = Copy(s.Secondary) },
            Text t => Line(t.Value, t.Style),
            Image i => Media(i.Source),
            Picture p => Media(p.Fallback),
            RawButton or RawInput or RawSelect or RawFileInput or RawTextArea or RawCheckbox or RawRadio =>
                Widgets.SizedBox(width: Length.Rem(7), height: Length.Rem(2.5)).Class("hw-placeholder"),
            _ => fallback?.Invoke(node) is { } shape ? Project(shape, null) : Line(null, null),
        };
    }

    private static Widget Media(ImageSource source) =>
        new MediaBlock(Math.Max(1, source.Width), Math.Max(1, source.Height));

    private static Widget Line(string? text, TextStyle? style)
    {
        var count = Math.Clamp(((text?.Length ?? 20) + 4) / 5, 1, 48);
        var mask = string.Join(" ", Enumerable.Repeat("\u2007\u2007\u2007\u2007", count));
        return Widgets.Text(mask, style is null ? null : style with { Color = null, Decoration = null })
            .Class("hw-placeholder-text");
    }

    private sealed record MediaBlock(int Width, int Height) : Widget
    {
        protected internal override void RenderCore(RenderContext ctx)
        {
            var el = ctx.Element("div", Key, ctx.Layout.Fill((false, false))).Class("hw-placeholder")
                .Style("width", Css.Px(Width)).Style("max-width", "100%")
                .Style("aspect-ratio", FormattableString.Invariant($"{Width} / {Height}"));
            el.Open();
            el.Close();
        }
    }
}
