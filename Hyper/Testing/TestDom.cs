using System.Text;
using System.Text.Json.Nodes;

namespace Hyper.Testing;

/// <summary>
/// A small stand-in for the browser in tests: it parses Hyper's HTML, applies Datastar's element and signals events the
/// way the browser would, and prints the tree again. It handles the well-formed HTML that Hyper writes, not HTML at large.
/// </summary>
internal sealed class TestDom
{
    public abstract class Node;

    public sealed class Text(string raw) : Node
    {
        public string Raw { get; } = raw;
    }

    public sealed class Element(string tag) : Node
    {
        public string Tag { get; } = tag;
        public List<(string Name, string? Value)> Attrs { get; } = [];
        public List<Node> Children { get; } = [];
        public bool SelfClosed { get; set; }
        public Element? Parent { get; set; }
        public string? Id => Attrs.FirstOrDefault(a => a.Name == "id").Value;
    }

    private static readonly HashSet<string> Void = ["area", "base", "br", "col", "embed", "hr", "img", "input", "link", "meta", "source", "track", "wbr"];
    private static readonly HashSet<string> RawText = ["script", "style", "textarea", "title"];

    public Element Root { get; }

    /// <summary>The browser's signals, as Datastar's store holds them after each merge.</summary>
    public JsonObject Signals { get; } = [];

    public TestDom(string html)
    {
        Root = new Element("#root");
        foreach (var node in Parse(html)) Add(Root, node);
    }

    private static void Add(Element parent, Node node)
    {
        parent.Children.Add(node);
        if (node is Element e) e.Parent = parent;
    }

    public static List<Node> Parse(string html)
    {
        var top = new Element("#fragment");
        var stack = new Stack<Element>();
        stack.Push(top);
        var i = 0;
        while (i < html.Length)
        {
            if (html[i] != '<')
            {
                var end = html.IndexOf('<', i);
                if (end < 0) end = html.Length;
                Add(stack.Peek(), new Text(html[i..end]));
                i = end;
                continue;
            }
            if (html.AsSpan(i).StartsWith("<!--"))
            {
                var end = html.IndexOf("-->", i, StringComparison.Ordinal) + 3;
                Add(stack.Peek(), new Text(html[i..end]));
                i = end;
                continue;
            }
            if (html[i + 1] == '/')
            {
                var end = html.IndexOf('>', i);
                var tag = html[(i + 2)..end];
                if (stack.Peek().Tag != tag) throw new FormatException($"</{tag}> closes <{stack.Peek().Tag}> at {i}.");
                stack.Pop();
                i = end + 1;
                continue;
            }
            i++;
            var start = i;
            while (html[i] is not (' ' or '>' or '/')) i++;
            var element = new Element(html[start..i]);
            while (true)
            {
                while (html[i] == ' ') i++;
                if (html[i] == '>') { i++; break; }
                if (html[i] == '/') { element.SelfClosed = true; i += 2; break; }
                var nameStart = i;
                while (html[i] is not ('=' or ' ' or '>' or '/')) i++;
                var name = html[nameStart..i];
                string? value = null;
                if (html[i] == '=')
                {
                    i++;
                    var quote = html[i];
                    var valueEnd = html.IndexOf(quote, i + 1);
                    value = html[(i + 1)..valueEnd];
                    i = valueEnd + 1;
                }
                element.Attrs.Add((name, value));
            }
            Add(stack.Peek(), element);
            if (element.SelfClosed || Void.Contains(element.Tag)) continue;
            if (RawText.Contains(element.Tag))
            {
                var close = html.IndexOf($"</{element.Tag}>", i, StringComparison.Ordinal);
                if (close > i) element.Children.Add(new Text(html[i..close]));
                i = close + element.Tag.Length + 3;
                continue;
            }
            stack.Push(element);
        }
        if (stack.Count != 1) throw new FormatException($"<{stack.Peek().Tag}> is never closed.");
        foreach (var child in top.Children) if (child is Element e) e.Parent = null;
        return top.Children;
    }

    public Element? Find(string id) => Find(Root, id);

    private static Element? Find(Element e, string id)
    {
        if (e.Id == id) return e;
        foreach (var child in e.Children)
            if (child is Element c && Find(c, id) is { } found) return found;
        return null;
    }

    private Element Target(string selector)
    {
        var id = selector.StartsWith('#') ? selector[1..] : selector["[id=\"".Length..^"\"]".Length];
        return Find(id) ?? throw new InvalidOperationException($"No element matches {selector}.");
    }

    /// <summary>Applies the events of an SSE response, in order. Returns how many element and signals events it applied.</summary>
    public int Apply(string sse)
    {
        var applied = 0;
        foreach (var block in sse.Split("\n\n", StringSplitOptions.RemoveEmptyEntries))
        {
            var lines = block.Split('\n');
            var kind = lines.FirstOrDefault(l => l.StartsWith("event: "))?["event: ".Length..];
            if (kind is null) continue; // an id on its own
            var data = lines.Where(l => l.StartsWith("data: ")).Select(l => l["data: ".Length..]).ToList();
            string? Field(string name) => data.FirstOrDefault(d => d.StartsWith(name + " "))?[(name.Length + 1)..];
            if (kind == "datastar-patch-signals")
            {
                Merge(Signals, JsonNode.Parse(Field("signals")!)!.AsObject());
                applied++;
                continue;
            }
            var selector = Field("selector");
            var mode = Field("mode") ?? "outer";
            if (selector == "body") continue; // a script
            var html = string.Join("\n", data.Where(d => d.StartsWith("elements ")).Select(d => d["elements ".Length..]));
            var nodes = Parse(html).OfType<Element>().ToList();
            applied++;
            switch (mode)
            {
                case "remove":
                    var gone = Target(selector!);
                    gone.Parent!.Children.Remove(gone);
                    break;
                case "outer":
                    foreach (var node in nodes)
                    {
                        var old = (selector is null ? Find(node.Id!) : Target(selector)) ?? throw new InvalidOperationException($"No element has the id {node.Id}.");
                        var parent = old.Parent!;
                        parent.Children[parent.Children.IndexOf(old)] = node;
                        node.Parent = parent;
                    }
                    break;
                case "append":
                    foreach (var node in nodes) Add(Target(selector!), node);
                    break;
                case "prepend":
                    var list = Target(selector!);
                    for (var n = nodes.Count - 1; n >= 0; n--)
                    {
                        list.Children.Insert(0, nodes[n]);
                        nodes[n].Parent = list;
                    }
                    break;
                case "after":
                    var sibling = Target(selector!);
                    var at = sibling.Parent!.Children.IndexOf(sibling);
                    foreach (var node in nodes)
                    {
                        sibling.Parent.Children.Insert(++at, node);
                        node.Parent = sibling.Parent;
                    }
                    break;
                default:
                    throw new NotSupportedException(mode);
            }
        }
        return applied;
    }

    /// <summary>JSON merge patch, as Datastar applies it: null removes an entry, and objects merge.</summary>
    public static void Merge(JsonObject target, JsonObject patch)
    {
        foreach (var (name, value) in patch.ToList())
        {
            if (value is null) target.Remove(name);
            else if (value is JsonObject inner && target[name] is JsonObject existing) Merge(existing, inner);
            else target[name] = value.DeepClone();
        }
    }

    /// <summary>Prints the tree. Attributes in <paramref name="skip"/> are left out.</summary>
    public string Html(Func<string, bool>? skip = null)
    {
        var sb = new StringBuilder();
        foreach (var child in Root.Children) Write(sb, child, skip);
        return sb.ToString();
    }

    private static void Write(StringBuilder sb, Node node, Func<string, bool>? skip)
    {
        if (node is Text t)
        {
            sb.Append(t.Raw);
            return;
        }
        var e = (Element)node;
        sb.Append('<').Append(e.Tag);
        foreach (var (name, value) in e.Attrs)
        {
            if (skip?.Invoke(name) == true) continue;
            sb.Append(' ').Append(name);
            if (value is not null) sb.Append("=\"").Append(value).Append('"');
        }
        if (e.SelfClosed)
        {
            sb.Append("/>");
            return;
        }
        sb.Append('>');
        if (Void.Contains(e.Tag)) return;
        foreach (var child in e.Children) Write(sb, child, skip);
        sb.Append("</").Append(e.Tag).Append('>');
    }
}
