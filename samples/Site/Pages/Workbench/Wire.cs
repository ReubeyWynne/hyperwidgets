using Site.Docs;
using System.Text;
using System.Text.RegularExpressions;

namespace Site.Pages;

/// <summary>
/// Shows what the server sent for an example, taken from <see cref="Patch.RenderAsync"/>, so the page always matches the
/// real response. A command returns its patch through <see cref="Echo"/>, and the pane then shows that patch.
/// </summary>
public static partial class Wire
{
    /// <summary>The pane before any command has run.</summary>
    public static Widget Idle(Key key, string hint) =>
        Container(key: key, child: Panel("What the server sent", Text(hint, style: TextStyle.Muted)));

    /// <summary>The pane for the patch that a command or a load sent.</summary>
    public static async Task<Widget> Pane(Key key, Patch patch, IServiceProvider services, string title)
    {
        var fragments = await patch.RenderAsync(services);
        var text = new StringBuilder();
        foreach (var op in patch.Ops)
            if (op.Kind is PatchOpKind.Remove or PatchOpKind.Signals or PatchOpKind.Script)
                text.Append("<!-- ").Append(Verb(op.Kind)).Append(' ').Append(Target(op)).AppendLine(" -->");
        foreach (var fragment in fragments)
        {
            text.Append("<!-- ").Append(Verb(fragment.Kind)).Append(' ').Append(fragment.Target is null ? "" : "#" + fragment.Target).AppendLine(" -->");
            text.AppendLine(Pretty(fragment.Html));
        }
        return Container(key: key, child: Panel("What the server sent", Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 8, children: [
            Text(title, style: TextStyle.Muted),
            new CodeBlock(text.ToString().TrimEnd(), "html", ShowCopy: true),
        ])));
    }

    private static string Target(PatchOp op) => op.Kind == PatchOpKind.Signals ? op.Target ?? "" : op.Target is null ? "" : "#" + op.Target;

    private static string Verb(PatchOpKind kind) => kind switch
    {
        PatchOpKind.Append => "Append to",
        PatchOpKind.Prepend => "Prepend to",
        PatchOpKind.After => "Insert after",
        PatchOpKind.Remove => "Remove",
        PatchOpKind.Signals => "Set signals",
        PatchOpKind.Script => "Run script",
        PatchOpKind.WholePage => "Replace the app element",
        _ => "Morph",
    };

    private static readonly HashSet<string> Void =
        ["area", "base", "br", "col", "embed", "hr", "img", "input", "link", "meta", "source", "track", "wbr", "path", "use", "rect", "circle", "line"];

    /// <summary>Puts each tag on its own line and indents by depth, so that the markup is easy to read.</summary>
    public static string Pretty(string html)
    {
        var tokens = Tokens().Matches(html).Select(m => m.Value).Where(t => t.Trim().Length > 0).ToList();
        var sb = new StringBuilder();
        var depth = 0;
        for (var i = 0; i < tokens.Count; i++)
        {
            var token = tokens[i].Trim();
            if (!token.StartsWith('<'))
            {
                sb.Append(' ', depth * 2).AppendLine(token);
                continue;
            }
            var closing = token.StartsWith("</", StringComparison.Ordinal);
            var name = TagName().Match(token).Groups[1].Value.ToLowerInvariant();
            var selfClosing = token.EndsWith("/>", StringComparison.Ordinal) || Void.Contains(name) || token.StartsWith("<!", StringComparison.Ordinal);
            if (closing) depth = Math.Max(0, depth - 1);
            // <b>text</b> stays on one line.
            if (!closing && !selfClosing && i + 2 < tokens.Count && !tokens[i + 1].StartsWith('<') && tokens[i + 2].StartsWith("</", StringComparison.Ordinal))
            {
                sb.Append(' ', depth * 2).Append(token).Append(tokens[i + 1].Trim()).AppendLine(tokens[i + 2].Trim());
                i += 2;
                continue;
            }
            sb.Append(' ', depth * 2).AppendLine(token);
            if (!closing && !selfClosing) depth++;
        }
        return sb.ToString().TrimEnd();
    }

    [GeneratedRegex(@"<[^>]*>|[^<]+")]
    private static partial Regex Tokens();

    [GeneratedRegex(@"^</?([A-Za-z][A-Za-z0-9-]*)")]
    private static partial Regex TagName();
}

/// <summary>
/// A service that a command asks for in its parameters. It adds a pane to a patch that shows the HTML and the other
/// steps that the patch sends, so a command never looks up services itself.
/// </summary>
public sealed class WireEcho(IServiceProvider services)
{
    public async Task<Patch> Echo(Patch patch, Key pane, string title) =>
        patch + Patch.Widgets(await Wire.Pane(pane, patch, services, title));
}
