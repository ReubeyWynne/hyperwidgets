using Site.Docs;
using System.Text;
using System.Text.RegularExpressions;

namespace Site.Pages;

/// <summary>
/// The pane beside an example that shows the bytes of the server's last response. It belongs to this site and not to
/// Hyper: <see cref="WirePanes"/> copies each action's response into the pane as it leaves the server, so a region's own
/// code never mentions it.
/// </summary>
public static partial class Wire
{
    /// <summary>The pane before any action has run.</summary>
    public static Widget Idle(Key key, string hint) =>
        Container(key: key, child: Panel("What the server sent", Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 8, children: [
            Text(hint, style: TextStyle.Muted),
            Text(Note, style: TextStyle.Muted),
        ])));

    private const string Note =
        "This pane is not part of the example. The site copies each response into it so that you can read it. The markup is indented here, and the server sends it on one line.";

    /// <summary>The pane for a response: its event stream with each element patch indented.</summary>
    public static Widget Pane(Key key, string response) =>
        Container(key: key, child: Panel("What the server sent", Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 8, children: [
            Text(Note, style: TextStyle.Muted),
            new CodeBlock(Describe(response), "html", ShowCopy: true),
        ])));

    /// <summary>Indents the markup of every <c>data: elements</c> line and leaves the other lines as they were sent.</summary>
    public static string Describe(string response)
    {
        const string Prefix = "data: elements ";
        var text = new StringBuilder();
        foreach (var line in response.ReplaceLineEndings("\n").Split('\n'))
        {
            if (!line.StartsWith(Prefix, StringComparison.Ordinal)) { text.AppendLine(line); continue; }
            foreach (var part in Pretty(line[Prefix.Length..]).Split('\n'))
                text.Append(Prefix).AppendLine(part);
        }
        return text.ToString().TrimEnd();
    }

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
/// Adds a pane to the response of each action in the workbench's regions. The regions stay free of it: they return their
/// patches and nothing else.
/// </summary>
public static class WirePanes
{
    public static IApplicationBuilder UseWirePanes(this IApplicationBuilder app) => app.Use(async (context, next) =>
    {
        if (!HttpMethods.IsPost(context.Request.Method) || PaneFor(context.Request.Path) is not { } pane)
        {
            await next(context);
            return;
        }

        var original = context.Response.Body;
        using var buffer = new MemoryStream();
        context.Response.Body = buffer;
        try { await next(context); }
        finally { context.Response.Body = original; }

        var response = Encoding.UTF8.GetString(buffer.GetBuffer(), 0, (int)buffer.Length);
        var extra = "";
        if (response.Length > 0 && context.Response.ContentType?.StartsWith("text/event-stream", StringComparison.Ordinal) == true)
        {
            var fragments = await Patch.Widgets(Wire.Pane(pane, response)).RenderAsync(context.RequestServices);
            extra = "event: datastar-patch-elements\n"
                + string.Concat(fragments[0].Html.ReplaceLineEndings("\n").Split('\n').Select(l => "data: elements " + l + "\n"))
                + "\n";
        }
        await original.WriteAsync(Encoding.UTF8.GetBytes(response + extra), context.RequestAborted);
    });

    /// <summary>The key of the pane that belongs to an action's region, or null when the region has none.</summary>
    private static Key? PaneFor(PathString path)
    {
        var parts = path.Value?.Split('/', StringSplitOptions.RemoveEmptyEntries) ?? [];
        return parts switch
        {
            ["regions", "team", var id, ..] when Key.IsValid($"team-{id}-wire") => Key.From($"team-{id}-wire"),
            ["regions", "support", ..] => Key.From("support-wire"),
            _ => null,
        };
    }
}
