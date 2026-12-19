using System.Text;

namespace Site.Docs;

public static class DocMarkdown
{
    private const string GitHubBlobBase = "https://github.com/ReubeyWynne/hyperwidgets/blob/main/";

    private static readonly Dictionary<string, (string Src, int Width, int Height)> KnownImages = new(StringComparer.OrdinalIgnoreCase)
    {
        ["images/kit.gif"] = ("/images/kit.gif", 820, 522),
        ["images/responsive.gif"] = ("/images/responsive.gif", 720, 478),
        ["images/portfolio.png"] = ("/images/portfolio.png", 1280, 800),
        ["images/skirmish.png"] = ("/images/skirmish.png", 1280, 800),
        ["images/showcase.png"] = ("/images/showcase.png", 1280, 800),
        ["images/site-home-desktop.png"] = ("/images/site-home-desktop.png", 1440, 900),
        ["images/site-home-dark.png"] = ("/images/site-home-dark.png", 1440, 900),
        ["images/site-kit-desktop.png"] = ("/images/site-kit-desktop.png", 1440, 900),
        ["images/site-mobile.png"] = ("/images/site-mobile.png", 390, 844),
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
                var (lang, title) = ParseFenceHeader(trimmed[3..]);
                var codeLines = new List<string>();
                i++;
                while (i < lines.Length && !lines[i].Trim().StartsWith("```", StringComparison.Ordinal))
                {
                    codeLines.Add(lines[i]);
                    i++;
                }
                if (i < lines.Length) i++;
                blocks.Add(new CodeFenceBlock(string.Join('\n', codeLines), lang, title));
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
                if (level is 2 or 3) outline.Add(new DocHeading(level, id, headingText));
                i++;
                continue;
            }

            pendingAnchorId = null;

            if (IsHorizontalRule(trimmed))
            {
                blocks.Add(new RuleBlock());
                i++;
                continue;
            }

            if (TryParseImage(trimmed, out var imgPath, out var altText))
            {
                if (KnownImages.TryGetValue(imgPath, out var imgInfo))
                    blocks.Add(new ImageBlock(imgInfo.Src, altText, imgInfo.Width, imgInfo.Height));
                else
                    blocks.Add(new ParagraphBlock([new PlainInline(string.IsNullOrEmpty(altText) ? imgPath : altText)]));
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

                if (TryExtractCallout(qLines, out var kind, out var calloutBody))
                    blocks.Add(new CalloutBlock(kind, ParseInlines(calloutBody)));
                else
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
                var items = new List<DocListItem>();
                while (i < lines.Length && !IsIndented(lines[i]) && IsUnorderedItem(lines[i].Trim()))
                {
                    items.Add(ReadListItem(lines, ref i, lines[i].Trim()[2..].TrimStart()));
                }
                blocks.Add(new ListBlock(false, items));
                continue;
            }

            if (TryReadOrderedItem(trimmed, out var firstOrdered))
            {
                var items = new List<DocListItem>
                {
                    ReadListItem(lines, ref i, firstOrdered),
                };
                while (i < lines.Length && !IsIndented(lines[i]) && TryReadOrderedItem(lines[i].Trim(), out var nextOrdered))
                {
                    items.Add(ReadListItem(lines, ref i, nextOrdered));
                }
                blocks.Add(new ListBlock(true, items));
                continue;
            }

            var paraLines = new List<string>();
            while (i < lines.Length)
            {
                var cur = lines[i].Trim();
                if (cur.Length == 0 || cur.StartsWith("```", StringComparison.Ordinal) || TryParseHeading(cur, out _, out _)
                    || TryParseAnchorLine(cur, out _) || IsHorizontalRule(cur) || IsUnorderedItem(cur)
                    || TryReadOrderedItem(cur, out _) || cur.StartsWith("> ", StringComparison.Ordinal) || cur == ">"
                    || cur.StartsWith('|') || TryParseImage(cur, out _, out _))
                    break;
                paraLines.Add(cur);
                i++;
            }
            var paraText = string.Join(' ', paraLines);
            leadText ??= StripMarkdown(paraText);
            blocks.Add(new ParagraphBlock(ParseInlines(paraText)));
        }

        var wordCount = CountWords(blocks);
        var readingMinutes = Math.Max(1, (int)Math.Ceiling(wordCount / 210.0));
        return new DocDocument(entry, leadText ?? entry.Summary, readingMinutes, outline, blocks);
    }

    public static Widget RenderDocument(DocDocument doc) => RenderBlocks(doc.Blocks);

    public static Widget RenderBlocks(IReadOnlyList<DocBlock> blocks)
    {
        var children = new List<Widget>(blocks.Count);
        foreach (var block in blocks)
            children.Add(RenderBlock(block));
        return Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: Space.Md, children: children)
            .Class("site-doc-prose");
    }

    public static Widget RenderInlineMarkdown(string text) =>
        RichText(ToSpans(ParseInlines(text)));

    public static IReadOnlyList<DocSection> ExtractSections(DocDocument doc)
    {
        var sections = new List<DocSection>();
        var currentId = "";
        var currentTitle = doc.Entry.Title;
        var currentLevel = 1;
        var sb = new StringBuilder();

        void Flush()
        {
            var text = sb.ToString().Trim();
            if (text.Length > 0 || currentLevel > 1)
                sections.Add(new DocSection(currentId, currentTitle, currentLevel, text));
            sb.Clear();
        }

        foreach (var block in doc.Blocks)
        {
            if (block is HeadingBlock h)
            {
                Flush();
                currentId = h.Id;
                currentTitle = h.Text;
                currentLevel = h.Level;
                continue;
            }
            AppendBlockText(sb, block);
        }
        Flush();
        return sections;
    }

    private static DocListItem ReadListItem(string[] lines, ref int i, string initialText)
    {
        var itemText = new StringBuilder(initialText);
        var children = new List<IReadOnlyList<InlinePart>>();
        i++;

        while (i < lines.Length)
        {
            var raw = lines[i];
            if (!IsIndented(raw)) break;
            var t = raw.Trim();
            if (t.Length == 0 || t.StartsWith("```", StringComparison.Ordinal)) break;

            if (IsUnorderedItem(t))
            {
                var sub = new StringBuilder(t[2..].TrimStart());
                i++;
                while (i < lines.Length && IsListContinuation(lines[i]))
                {
                    sub.Append(' ').Append(lines[i].Trim());
                    i++;
                }
                children.Add(ParseInlines(sub.ToString()));
                continue;
            }

            if (TryReadOrderedItem(t, out _)) break;
            itemText.Append(' ').Append(t);
            i++;
        }

        return new DocListItem(ParseInlines(itemText.ToString()), children);
    }

    private static (string? Lang, string? Title) ParseFenceHeader(string rawHeader)
    {
        var trimmed = rawHeader.Trim();
        if (trimmed.Length == 0) return (null, null);

        var titleIdx = trimmed.IndexOf("title=", StringComparison.OrdinalIgnoreCase);
        if (titleIdx >= 0)
        {
            var langPart = trimmed[..titleIdx].Trim();
            var valPart = trimmed[(titleIdx + 6)..].Trim();
            if (valPart.Length >= 2 && ((valPart[0] == '"' && valPart[^1] == '"') || (valPart[0] == '\'' && valPart[^1] == '\'')))
                valPart = valPart[1..^1];
            return (langPart.Length == 0 ? null : langPart, valPart.Length == 0 ? null : valPart);
        }

        var space = trimmed.IndexOfAny([' ', '\t']);
        if (space > 0)
        {
            var lang = trimmed[..space].Trim();
            var rest = trimmed[(space + 1)..].Trim();
            if (rest.Length >= 2 && ((rest[0] == '"' && rest[^1] == '"') || (rest[0] == '\'' && rest[^1] == '\'')))
                rest = rest[1..^1];
            return (lang, rest.Length == 0 ? null : rest);
        }

        return (trimmed, null);
    }

    private static bool TryExtractCallout(List<string> qLines, out string kind, out string body)
    {
        kind = "";
        body = "";
        if (qLines.Count == 0) return false;

        var first = qLines[0].Trim();
        foreach (var candidate in new[] { "NOTE", "TIP", "IMPORTANT", "WARNING" })
        {
            var marker = $"[!{candidate}]";
            if (first.StartsWith(marker, StringComparison.OrdinalIgnoreCase))
            {
                kind = candidate.ToLowerInvariant();
                var rem = first[marker.Length..].Trim();
                var parts = new List<string>();
                if (rem.Length > 0) parts.Add(rem);
                for (var k = 1; k < qLines.Count; k++)
                {
                    if (!string.IsNullOrWhiteSpace(qLines[k]))
                        parts.Add(qLines[k].Trim());
                }
                body = string.Join(' ', parts);
                return body.Length > 0;
            }
        }
        return false;
    }

    private static int CountWords(List<DocBlock> blocks)
    {
        var sb = new StringBuilder();
        foreach (var b in blocks) AppendBlockText(sb, b);
        var count = 0;
        var inWord = false;
        for (var i = 0; i < sb.Length; i++)
        {
            if (char.IsWhiteSpace(sb[i]))
                inWord = false;
            else if (!inWord)
            {
                inWord = true;
                count++;
            }
        }
        return count;
    }

    private static void AppendBlockText(StringBuilder sb, DocBlock block)
    {
        switch (block)
        {
            case ParagraphBlock p:
                AppendInlines(sb, p.Parts);
                sb.Append(' ');
                break;
            case QuoteBlock q:
                AppendInlines(sb, q.Parts);
                sb.Append(' ');
                break;
            case CalloutBlock c:
                AppendInlines(sb, c.Parts);
                sb.Append(' ');
                break;
            case ListBlock list:
                foreach (var item in list.Items)
                {
                    AppendInlines(sb, item.Parts);
                    sb.Append(' ');
                    foreach (var child in item.Children)
                    {
                        AppendInlines(sb, child);
                        sb.Append(' ');
                    }
                }
                break;
            case TableBlock t:
                foreach (var h in t.Headers) { AppendInlines(sb, h); sb.Append(' '); }
                foreach (var r in t.Rows)
                    foreach (var c in r) { AppendInlines(sb, c); sb.Append(' '); }
                break;
            case CodeFenceBlock c:
                sb.Append(c.Code).Append(' ');
                break;
        }
    }

    private static void AppendInlines(StringBuilder sb, IReadOnlyList<InlinePart> parts)
    {
        foreach (var part in parts)
        {
            sb.Append(part switch
            {
                PlainInline p => p.Text,
                BoldInline b => b.Text,
                BoldCodeInline bc => bc.Text,
                ItalicInline e => e.Text,
                CodeInline c => c.Text,
                LinkInline a => a.Label,
                _ => "",
            });
        }
    }

    private static Widget RenderBlock(DocBlock block) => block switch
    {
        HeadingBlock h => RenderHeading(h),

        ParagraphBlock p => RichText(ToSpans(p.Parts)),

        ListBlock list => Column(
            tag: list.Ordered ? SemanticTag.OrderedList : SemanticTag.UnorderedList,
            crossAxisAlignment: CrossAxisAlignment.Stretch,
            spacing: 6,
            children: [
                .. list.Items.Select(RenderListItem),
            ]).Class(list.Ordered ? "site-doc-olist" : "site-doc-list"),

        QuoteBlock q => Container(child: RichText(ToSpans(q.Parts))).Class("site-doc-quote"),

        CalloutBlock c => Container(child: Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 4, children: [
            Text(CalloutTitle(c.Kind)).Class("site-callout-title"),
            RichText(ToSpans(c.Parts)),
        ])).Class($"site-callout site-callout-{c.Kind}"),

        CodeFenceBlock c => new CodeBlock(c.Code, c.Language, ShowCopy: true, Title: c.Title),

        TableBlock t => Scroll(
            RawTable(
                [.. t.Headers.Select(h => (Widget?)RichText(ToSpans(h)))],
                [.. t.Rows.Select(r => (IReadOnlyList<Widget?>)[.. r.Select(c => (Widget?)RichText(ToSpans(c)))])])
            .Class("site-doc-table"),
            direction: Axis.Horizontal).Class("site-table-scroll"),

        ImageBlock img => Image(new ImageSource(img.Src, img.Width, img.Height), img.Alt, ImageLoading.Lazy)
            .Class("site-doc-img"),

        RuleBlock => Rule(),

        _ => SizedBox(),
    };

    private static Widget RenderListItem(DocListItem item)
    {
        if (item.Children.Count == 0)
            return Container(tag: SemanticTag.ListItem, child: RichText(ToSpans(item.Parts)));

        return Column(tag: SemanticTag.ListItem, crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 6, children: [
            RichText(ToSpans(item.Parts)),
            Column(tag: SemanticTag.UnorderedList, crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 4, children: [
                .. item.Children.Select(c => Container(tag: SemanticTag.ListItem, child: RichText(ToSpans(c)))),
            ]).Class("site-doc-sublist"),
        ]);
    }

    private static string CalloutTitle(string kind) => kind switch
    {
        "tip" => "Tip",
        "important" => "Important",
        "warning" => "Warning",
        _ => "Note",
    };

    private static Widget RenderHeading(HeadingBlock h)
    {
        var heading = Heading(MapLevel(h.Level), h.Text, style: h.Level <= 2 ? TextStyle.Headline : TextStyle.Title)
            .Class("ui-heading site-doc-heading")
            .Attr("id", h.Id);

        if (h.Level is not (2 or 3)) return heading;

        return Row(mainAxisSize: MainAxisSize.Min, crossAxisAlignment: CrossAxisAlignment.Center, spacing: 6, children: [
            Flexible(heading),
            Link($"#{h.Id}", Text("#"), navigation: LinkNavigation.Document)
                .Class("site-anchor").Attr("data-copy-href")
                .Attr("aria-label", $"Copy link to {h.Text}"),
        ]).Class("site-heading-row");
    }

    private static HeadingLevel MapLevel(int level) => level switch
    {
        1 => HeadingLevel.H1,
        2 => HeadingLevel.H2,
        3 => HeadingLevel.H3,
        4 => HeadingLevel.H4,
        _ => HeadingLevel.H5,
    };

    private static readonly TextStyle BoldStyle = new(Weight: FontWeight.Bold);

    private static TextSpan[] ToSpans(IReadOnlyList<InlinePart> parts)
    {
        var spans = new TextSpan[parts.Count];
        for (var i = 0; i < parts.Count; i++)
        {
            spans[i] = parts[i] switch
            {
                PlainInline p => Span(p.Text),
                BoldInline b => Strong(b.Text),
                BoldCodeInline bc => Code(bc.Text, BoldStyle),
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
                    AppendBoldParts(parts, text[(i + 2)..close]);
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

    private static void AppendBoldParts(List<InlinePart> parts, string boldText)
    {
        var pos = 0;
        while (pos < boldText.Length)
        {
            var tick = boldText.IndexOf('`', pos);
            if (tick < 0)
            {
                parts.Add(new BoldInline(boldText[pos..]));
                return;
            }
            var end = boldText.IndexOf('`', tick + 1);
            if (end < 0)
            {
                parts.Add(new BoldInline(boldText[pos..]));
                return;
            }
            if (tick > pos) parts.Add(new BoldInline(boldText[pos..tick]));
            parts.Add(new BoldCodeInline(boldText[(tick + 1)..end]));
            pos = end + 1;
        }
    }

    private static string CleanLinkLabel(string label)
    {
        var trimmed = label.Trim();
        if (trimmed.Length >= 2 && trimmed[0] == '`' && trimmed[^1] == '`')
            return trimmed[1..^1];
        return trimmed.Replace("`", "");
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

    private static bool IsHorizontalRule(string trimmed)
    {
        if (trimmed.Length < 3) return false;
        char marker = '\0';
        var count = 0;
        foreach (var c in trimmed)
        {
            if (c == ' ') continue;
            if (c is '-' or '*' or '_')
            {
                if (marker == '\0') marker = c;
                else if (marker != c) return false;
                count++;
            }
            else return false;
        }
        return count >= 3;
    }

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

    private static bool IsIndented(string rawLine) =>
        rawLine.Length > 0 && char.IsWhiteSpace(rawLine[0]);

    private static bool IsListContinuation(string rawLine)
    {
        if (!IsIndented(rawLine)) return false;
        var t = rawLine.Trim();
        return t.Length > 0 && !IsUnorderedItem(t) && !TryReadOrderedItem(t, out _) && !t.StartsWith("```", StringComparison.Ordinal);
    }

    private static string Slugify(string text)
    {
        var sb = new StringBuilder(text.Length);
        foreach (var ch in text.ToLowerInvariant())
        {
            if (char.IsLetterOrDigit(ch))
                sb.Append(ch);
            else if (ch is ' ' or '-' && sb.Length > 0 && sb[^1] != '-')
                sb.Append('-');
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
                BoldCodeInline bc => bc.Text,
                ItalicInline e => e.Text,
                CodeInline c => c.Text,
                LinkInline a => a.Label,
                _ => "",
            });
        }
        return sb.ToString();
    }
}
