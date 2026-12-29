using Hyper.Nodes;

namespace Hyper;

internal static class Structure
{
    public static IEnumerable<Widget> Children(Widget widget)
    {
        switch (widget)
        {
            case Flex f: return Present(f.Children);
            case Stack s: return Present(s.Children);
            case Wrap w: return Present(w.Children);
            case AutoGrid g: return Present(g.Children);
            case Split s: return [s.Primary, s.Secondary];
            case RawTable t: return Present(t.Headers.Concat(t.Rows.SelectMany(row => row)));
            case Details d: return [d.Summary, d.Content];
            default:
                var child = widget switch
                {
                    Box b => b.Child,
                    ConstrainedBox b => b.Child,
                    Align a => a.Child,
                    Positioned p => p.Child,
                    Scroll s => s.Child,
                    Expanded e => e.Child,
                    Flexible f => f.Child,
                    Attributes a => a.Child,
                    Nodes.Theme t => t.Child,
                    CustomProperty p => p.Child,
                    Link l => l.Child,
                    RawButton b => b.Child,
                    RawCheckbox c => c.Label,
                    RawDialog d => d.Child,
                    Deferred d => d.Placeholder,
                    _ => null,
                };
                return child is null ? [] : [child];
        }

        static IEnumerable<Widget> Present(IEnumerable<Widget?> items) => items.OfType<Widget>();
    }
}
