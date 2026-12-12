using System.Text;

namespace Site.Docs;

public static class DocMarkdown
{
    private const string GitHubBlobBase = "https://github.com/ReubeyWynne/hyperwidgets/blob/main/";

    private static readonly Dictionary<string, (string Src, int Width, int Height)> KnownImages = new(StringComparer.OrdinalIgnoreCase)
    {
        ["images/kit.gif"] = ("/images/kit.gif", 820, 522),
        ["images/responsive.gif"] = ("/images/responsive.gif", 720, 478),
    };

    public static DocDocument Parse(DocEntry entry, string markdown)
    {
        var lines = markdown.ReplaceLineEndings("\n").Split('\n');
        var blocks = new List<DocBlock>();
        var outline = new List<DocHeading>();
        var usedIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        string? pendingAnchorId = null;
        string? leadText = null;
        var skippedTitle = false;

        var i = 0;
        while (i < lines.Length)
        {
            var line = lines[i];
            var trimmed = line.Trim();

            if (trimmed.Length == 0)
            {
                i++;
                continue;
            }

            if (TryParseAnchorLine(trimmed, out var anchorId))
            {
                pendingAnchorId = anchorId;
                i++;
                continue;
            }

            if (trimmed.StartsWith("```", StringComparison.Ordinal))
            {
                var lang = trimmed.Length > 3 ? trimmed[3..].Trim() : null;
                var codeLines = new List<string>();
                i++;
                while (i < lines.Length && !lines[i].Trim().StartsWith("```", StringComparison.Ordinal))
                {
                    codeLines.Add(lines[i]);
                    i++;
                }
                if (i < lines.Length) i++;
                blocks.Add(new CodeFenceBlock(string.Join('\n', codeLines), lang));
                pendingAnchorId = null;
                continue;
            }

            if (TryParseHeading(trimmed, out var level, out var headingText))
            {
                if (level == 1 && !skippedTitle)
                {
                    skippedTitle = true;
                    pendingAnchorId = null;
                    i++;
                    continue;
                }
                var id = pendingAnchorId ?? Slugify(headingText);
                pendingAnchorId = null;
                if (!usedIds.Add(id))
                {
                    var suffix = 2;
                    while (!usedIds.Add($"{id}-{suffix}")) suffix++;
                    id = $"{id}-{suffix}";
                }
                blocks.Add(new HeadingBlock(level, id, headingText));
                if (level == 2) outline.Add(new DocHeading(level, id, headingText));
                i++;
                continue;
            }

            pendingAnchorId = null;

            if (TryParseImage(trimmed, out var imgPath, out var altText) && KnownImages.TryGetValue(imgPath, out var imgInfo))
            {
                blocks.Add(new ImageBlock(imgInfo.Src, altText, imgInfo.Width, imgInfo.Height));
                i++;
                continue;
            }

            if (trimmed.StartsWith("> ", StringComparison.Ordinal) || trimmed == ">")
            {
                var qLines = new List<string>();
                while (i < lines.Length && lines[i].Trim().StartsWith('>'))
                {
                    var q = lines[i].Trim();
                    qLines.Add(q.Length > 1 ? q[1..].TrimStart() : "");
                    i++;
                }
                blocks.Add(new QuoteBlock(ParseInlines(string.Join(' ', qLines))));
                continue;
            }

            if (trimmed.StartsWith('|') && i + 1 < lines.Length && IsTableSeparator(lines[i + 1].Trim()))
            {
                var headers = SplitTableRow(trimmed).Select(ParseInlines).ToArray();
                i += 2;
                var rows = new List<IReadOnlyList<InlinePart>[]>();
                while (i < lines.Length && lines[i].Trim().StartsWith('|'))
                {
                    var rowCells = SplitTableRow(lines[i].Trim());
                    var normalized = new IReadOnlyList<InlinePart>[headers.Length];
                    for (var c = 0; c < headers.Length; c++)
                        normalized[c] = c < rowCells.Count ? ParseInlines(rowCells[c]) : [];
                    rows.Add(normalized);
                    i++;
                }
                blocks.Add(new TableBlock(headers, rows));
                continue;
            }

            if (IsUnorderedItem(trimmed))
            {
                var items = new List<IReadOnlyList<InlinePart>>();
                while (i < lines.Length && IsUnorderedItem(lines[i].Trim()))
                {
                    var itemText = new StringBuilder(lines[i].Trim()[2..].TrimStart());
                    i++;
                    while (i < lines.Length && IsListContinuation(lines[i]))
                    {
                        itemText.Append(' ').Append(lines[i].Trim());
                        i++;
                    }
                    items.Add(ParseInlines(itemText.ToString()));
                }
                blocks.Add(new ListBlock(false, items));
                continue;
            }

            if (TryReadOrderedItem(trimmed, out var firstOrdered))
            {
                var items = new List<IReadOnlyList<InlinePart>>();
                var cur = new StringBuilder(firstOrdered);
                i++;
                while (i < lines.Length && IsListContinuation(lines[i]))
                {
                    cur.Append(' ').Append(lines[i].Trim());
                    i++;
                }
                items.Add(ParseInlines(cur.ToString()));
                while (i < lines.Length && TryReadOrderedItem(lines[i].Trim(), out var nextOrdered))
                {
                    cur = new StringBuilder(nextOrdered);
                    i++;
                    while (i < lines.Length && IsListContinuation(lines[i]))
                    {
                        cur.Append(' ').Append(lines[i].Trim());
                        i++;
                    }
                    items.Add(ParseInlines(cur.ToString()));
                }
                blocks.Add(new ListBlock(true, items));
                continue;
            }

            var paraLines = new List<string>();
            while (i < lines.Length)
            {
                var cur = lines[i].Trim();
                if (cur.Length == 0 || cur.StartsWith("```", StringComparison.Ordinal) || TryParseHeading(cur, out _, out _)
                    || TryParseAnchorLine(cur, out _) || IsUnorderedItem(cur) || TryReadOrderedItem(cur, out _)
                    || cur.StartsWith("> ", StringComparison.Ordinal) || cur.StartsWith('|') || TryParseImage(cur, out _, out _))
                    break;
                paraLines.Add(cur);
                i++;
            }
            var paraText = string.Join(' ', paraLines);
            leadText ??= StripMarkdown(paraText);
            blocks.Add(new ParagraphBlock(ParseInlines(paraText)));
        }

        return new DocDocument(entry, leadText ?? entry.Summary, outline, blocks);
    }

    public static Widget RenderDocument(DocDocument doc)
    {
        var children = new List<Widget>(doc.Blocks.Count);
        foreach (var block in doc.Blocks)
            children.Add(RenderBlock(block));
        return Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: Space.Md, children: children)
            .Class("site-doc-prose");
    }

    private static Widget RenderBlock(DocBlock block) => block switch
    {
        HeadingBlock h => Heading(MapLevel(h.Level), h.Text,
                style: h.Level <= 2 ? TextStyle.Headline : TextStyle.Title)
            .Class("ui-heading site-doc-heading")
            .Attr("id", h.Id),

        ParagraphBlock p => RichText(ToSpans(p.Parts)),

        ListBlock list => Column(
            tag: list.Ordered ? SemanticTag.OrderedList : SemanticTag.UnorderedList,
            crossAxisAlignment: CrossAxisAlignment.Stretch,
            spacing: 6,
            children: [
                .. list.Items.Select(item =>
                    Container(tag: SemanticTag.ListItem, child: RichText(ToSpans(item)))),
            ]).Class(list.Ordered ? "site-doc-olist" : "site-doc-list"),

        QuoteBlock q => Container(child: RichText(ToSpans(q.Parts))).Class("site-doc-quote"),

        CodeFenceBlock c => new CodeBlock(c.Code, c.Language),

        TableBlock t => Scroll(
            RawTable(
                [.. t.Headers.Select(h => (Widget?)RichText(ToSpans(h)))],
                [.. t.Rows.Select(r => (IReadOnlyList<Widget?>)[.. r.Select(c => (Widget?)RichText(ToSpans(c)))])])
            .Class("site-doc-table"),
            direction: Axis.Horizontal).Class("site-table-scroll"),

        ImageBlock img => Image(new ImageSource(img.Src, img.Width, img.Height), img.Alt, ImageLoading.Lazy)
            .Class("site-doc-img"),

        _ => SizedBox(),
    };

    private static HeadingLevel MapLevel(int level) => level switch
    {
        1 => HeadingLevel.H1,
        2 => HeadingLevel.H2,
        3 => HeadingLevel.H3,
        4 => HeadingLevel.H4,
        _ => HeadingLevel.H5,
    };

    private static TextSpan[] ToSpans(IReadOnlyList<InlinePart> parts)
    {
        var spans = new TextSpan[parts.Count];
        for (var i = 0; i < parts.Count; i++)
        {
            spans[i] = parts[i] switch
            {
                PlainInline p => Span(p.Text),
                BoldInline b => Strong(b.Text),
                ItalicInline em => Em(em.Text),
                CodeInline c => Code(c.Text),
                LinkInline a => InlineLink(a.Href, a.Label),
                _ => Span(""),
            };
        }
        return spans;
    }

    private static List<InlinePart> ParseInlines(string text)
    {
        var parts = new List<InlinePart>();
        var buf = new StringBuilder();
        var i = 0;

        void Flush()
        {
            if (buf.Length == 0) return;
            parts.Add(new PlainInline(buf.ToString()));
            buf.Clear();
        }

        while (i < text.Length)
        {
            var c = text[i];

            if (c == '\\' && i + 1 < text.Length)
            {
                buf.Append(text[i + 1]);
                i += 2;
                continue;
            }

            if (c == '`')
            {
                var close = text.IndexOf('`', i + 1);
                if (close > i)
                {
                    Flush();
                    parts.Add(new CodeInline(text[(i + 1)..close]));
                    i = close + 1;
                    continue;
                }
            }

            if (c == '[' && TryReadMarkdownLink(text, i, out var label, out var href, out var nextPos))
            {
                Flush();
                parts.Add(new LinkInline(RewriteHref(href), CleanLinkLabel(label)));
                i = nextPos;
                continue;
            }

            if (c == '*' && i + 1 < text.Length && text[i + 1] == '*')
            {
                var close = text.IndexOf("**", i + 2, StringComparison.Ordinal);
                if (close > i + 2)
                {
                    Flush();
                    parts.Add(new BoldInline(text[(i + 2)..close]));
                    i = close + 2;
                    continue;
                }
            }

            if (c == '*' && (i + 1 >= text.Length || text[i + 1] != '*'))
            {
                var close = text.IndexOf('*', i + 1);
                if (close > i + 1 && !text[(i + 1)..close].Contains('`'))
                {
                    Flush();
                    parts.Add(new ItalicInline(text[(i + 1)..close]));
                    i = close + 1;
                    continue;
                }
            }

            buf.Append(c);
            i++;
        }

        Flush();
        return parts;
    }

    private static string CleanLinkLabel(string label)
    {
        var trimmed = label.Trim();
        return trimmed.Length >= 2 && trimmed[0] == '`' && trimmed[^1] == '`'
            ? trimmed[1..^1]
            : trimmed;
    }

    private static string RewriteHref(string href)
    {
        if (href.StartsWith('#') || href.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
            || href.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            return href;

        var hashIdx = href.IndexOf('#');
        var file = hashIdx >= 0 ? href[..hashIdx] : href;
        var fragment = hashIdx >= 0 ? href[hashIdx..] : "";

        if (file.EndsWith(".md", StringComparison.OrdinalIgnoreCase))
        {
            var slug = Path.GetFileNameWithoutExtension(file);
            if (DocCatalog.FindEntry(slug) is not null)
                return $"/docs/{slug}{fragment}";
        }

        if (file.StartsWith("../", StringComparison.Ordinal))
            return GitHubBlobBase + file[3..] + fragment;

        return GitHubBlobBase + "docs/" + href;
    }

    private static bool TryReadMarkdownLink(string text, int start, out string label, out string href, out int nextPos)
    {
        label = "";
        href = "";
        nextPos = start;

        var depth = 0;
        var closeBracket = -1;
        for (var i = start; i < text.Length; i++)
        {
            if (text[i] == '[') depth++;
            else if (text[i] == ']')
            {
                depth--;
                if (depth == 0) { closeBracket = i; break; }
            }
        }
        if (closeBracket < 0 || closeBracket + 1 >= text.Length || text[closeBracket + 1] != '(')
            return false;

        var parenDepth = 0;
        var closeParen = -1;
        for (var i = closeBracket + 1; i < text.Length; i++)
        {
            if (text[i] == '(') parenDepth++;
            else if (text[i] == ')')
            {
                parenDepth--;
                if (parenDepth == 0) { closeParen = i; break; }
            }
        }
        if (closeParen < 0) return false;

        label = text[(start + 1)..closeBracket];
        href = text[(closeBracket + 2)..closeParen].Trim();
        nextPos = closeParen + 1;
        return true;
    }

    private static bool TryParseAnchorLine(string line, out string id)
    {
        id = "";
        const string prefix = "<a id=\"";
        const string suffix = "\"></a>";
        if (!line.StartsWith(prefix, StringComparison.Ordinal) || !line.EndsWith(suffix, StringComparison.Ordinal))
            return false;
        id = line[prefix.Length..^suffix.Length];
        return id.Length > 0;
    }

    private static bool TryParseHeading(string line, out int level, out string text)
    {
        level = 0;
        text = "";
        while (level < line.Length && level < 6 && line[level] == '#') level++;
        if (level == 0 || level >= line.Length || line[level] != ' ')
            return false;
        text = CleanHeadingText(line[(level + 1)..].Trim());
        return text.Length > 0;
    }

    private static string CleanHeadingText(string raw) => raw.Replace("`", "");

    private static bool TryParseImage(string line, out string path, out string alt)
    {
        path = "";
        alt = "";
        if (!line.StartsWith("![", StringComparison.Ordinal)) return false;
        var closeBracket = line.IndexOf("](", StringComparison.Ordinal);
        if (closeBracket < 0 || !line.EndsWith(')')) return false;
        alt = line[2..closeBracket];
        path = line[(closeBracket + 2)..^1].Trim();
        return true;
    }

    private static bool IsTableSeparator(string line)
    {
        if (!line.StartsWith('|')) return false;
        var hasDash = false;
        foreach (var ch in line)
        {
            if (ch == '-') { hasDash = true; continue; }
            if (ch is '|' or ':' or ' ' or '\t') continue;
            return false;
        }
        return hasDash;
    }

    private static List<string> SplitTableRow(string line)
    {
        var trimmed = line.Trim().Trim('|');
        var cells = new List<string>();
        var cur = new StringBuilder();
        var inCode = false;
        for (var i = 0; i < trimmed.Length; i++)
        {
            var c = trimmed[i];
            if (c == '\\' && i + 1 < trimmed.Length && trimmed[i + 1] == '|')
            {
                cur.Append('|');
                i++;
                continue;
            }
            if (c == '`') inCode = !inCode;
            if (c == '|' && !inCode)
            {
                cells.Add(cur.ToString().Trim());
                cur.Clear();
                continue;
            }
            cur.Append(c);
        }
        cells.Add(cur.ToString().Trim());
        return cells;
    }

    private static bool IsUnorderedItem(string trimmed) =>
        trimmed.StartsWith("- ", StringComparison.Ordinal) || trimmed.StartsWith("* ", StringComparison.Ordinal);

    private static bool TryReadOrderedItem(string trimmed, out string body)
    {
        body = "";
        var i = 0;
        while (i < trimmed.Length && char.IsDigit(trimmed[i])) i++;
        if (i == 0 || i + 1 >= trimmed.Length || trimmed[i] != '.' || trimmed[i + 1] != ' ') return false;
        body = trimmed[(i + 2)..].TrimStart();
        return true;
    }

    private static bool IsListContinuation(string rawLine)
    {
        if (rawLine.Length == 0 || (!char.IsWhiteSpace(rawLine[0]))) return false;
        var t = rawLine.Trim();
        return t.Length > 0 && !IsUnorderedItem(t) && !TryReadOrderedItem(t, out _) && !t.StartsWith("```", StringComparison.Ordinal);
    }

    private static string Slugify(string text)
    {
        var sb = new StringBuilder(text.Length);
        var prevDash = false;
        foreach (var ch in text.ToLowerInvariant())
        {
            if (char.IsLetterOrDigit(ch))
            {
                sb.Append(ch);
                prevDash = false;
            }
            else if (!prevDash && sb.Length > 0)
            {
                sb.Append('-');
                prevDash = true;
            }
        }
        return sb.ToString().TrimEnd('-');
    }

    private static string StripMarkdown(string text)
    {
        var sb = new StringBuilder(text.Length);
        foreach (var part in ParseInlines(text))
        {
            sb.Append(part switch
            {
                PlainInline p => p.Text,
                BoldInline b => b.Text,
                ItalicInline e => e.Text,
                CodeInline c => c.Text,
                LinkInline a => a.Label,
                _ => "",
            });
        }
        return sb.ToString();
    }
}
