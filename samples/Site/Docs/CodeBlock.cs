using System.Text;

namespace Site.Docs;

public sealed record CodeBlock(string Code, string? Language = null, bool ShowCopy = true, string? Title = null) : Widget
{
    private static readonly HashSet<string> Keywords =
    [
        "abstract", "and", "as", "async", "await", "base", "bool", "break", "by", "case", "catch", "char",
        "checked", "class", "const", "continue", "decimal", "default", "delegate", "do", "double", "else",
        "enum", "extension", "false", "file", "finally", "fixed", "float", "for", "foreach", "from", "get",
        "global", "goto", "if", "implicit", "in", "init", "int", "interface", "internal", "is", "lock", "long",
        "namespace", "new", "not", "null", "object", "operator", "or", "out", "override", "params",
        "partial", "private", "protected", "public", "readonly", "record", "ref", "required", "return",
        "scoped", "sealed", "select", "set", "short", "sizeof", "static", "string", "struct", "switch",
        "this", "throw", "true", "try", "typeof", "uint", "ulong", "unchecked", "unsafe", "ushort",
        "using", "var", "virtual", "void", "volatile", "when", "where", "while", "with", "yield"
    ];

    private static readonly HashSet<string> KnownTypes =
    [
        "Alignment", "AppShell", "Axis", "BorderSide", "Breakpoint", "Brightness", "Browser", "ButtonVariant",
        "ChoiceOption", "ClientCode", "ClientPlugins", "ClientSignals", "Color", "ColorToken", "Colors",
        "ColumnWidth", "Command", "CommandAttribute", "Component", "CoreTokens", "CrossAxisAlignment",
        "CsrfExtensions", "CsrfMode", "Css", "CssStyle", "DataColumn", "DatastarActionAttribute",
        "DatastarAttributeAttribute", "DateOnly", "DateTime", "DateTimeOffset", "Density", "DialogClosedBy",
        "DomElement", "DomEvent", "DomObject", "DomStringMap", "Drafting", "EdgeInsets", "El", "EventModifiers",
        "EventName", "Events", "Expr", "FetchPriority", "FlexFit", "FontToken", "FontWeight", "Guid",
        "HeadingLevel", "HttpContext", "HttpRequest", "HyperEndpointExtensions", "HyperHostingExtensions",
        "HyperOptions", "HyperServiceExtensions", "HyperUIOptions", "IAsyncEnumerable", "IResult", "IRoute",
        "IScriptNonceFeature", "ITemplated", "ImageLoading", "ImageSource", "ImageToken", "InputType",
        "JsonSerializerContext", "KeyboardEvent", "KeywordToken", "Kit", "LayoutBuilder", "LayoutContext",
        "LayoutException", "Length", "LengthToken", "LinkNavigation", "LoadAttribute", "Lock",
        "MainAxisAlignment", "MainAxisSize", "MenuItem", "MouseEvent", "Page", "PageMetadata", "ParentKind",
        "Patch", "PatchOp", "PatchOpKind", "PatchStreamStats", "PictureSource", "PointerEvent", "PopoverMode",
        "Radius", "Region", "RegionAttribute", "RegionLoad", "RenderContext", "RenderRequest", "Result",
        "RouteAttribute", "ScriptNonce", "SemanticTag", "Signal", "SignalNameAttribute", "Signals",
        "SiteHeroLayout", "SiteLink", "SkipCsrfAttribute", "Space", "StackFit", "Status", "StreamRequest",
        "String", "SvgNode", "Task", "TemplateMarkers", "TemplateValues", "TextDecoration", "TextRole",
        "TextRoles", "TextSpan", "TextStyle", "TextStyles", "TextValue", "ThemeData", "ThemeMode", "TimeOnly",
        "TimeSpan", "Token", "Tokens", "UploadedFile", "Uri", "ValueTask", "WheelEvent", "Widget",
        "WidgetModifiers", "Widgets"
    ];

    private static readonly HashSet<string> ShellCommands =
    [
        "apt-get", "bash", "cat", "cd", "curl", "docker", "dotnet", "echo", "env", "export", "flyctl",
        "gh", "git", "grep", "ls", "mkdir", "node", "npm", "npx", "openssl", "python3", "rg", "rm",
        "sudo", "taskset", "test", "touch", "wrk"
    ];

    private static readonly SvgNode[] CopyIconNodes =
    [
        SvgNode.Rect(5.5, 5.5, 8, 8, ("rx", "1.5"), ("fill", "none"), ("stroke", "currentColor"), ("stroke-width", "1.4")),
        SvgNode.Path("M3.5 10.5H3A1.5 1.5 0 0 1 1.5 9V3A1.5 1.5 0 0 1 3 1.5h6A1.5 1.5 0 0 1 10.5 3v.5",
            ("fill", "none"), ("stroke", "currentColor"), ("stroke-width", "1.4"), ("stroke-linecap", "round")),
    ];

    public static InlineHighlightedCode HighlightInline(string code, string language = "csharp") =>
        new InlineHighlightedCode(code, language);

    protected override (bool Width, bool Height) Expands(RenderContext ctx) => (true, false);

    protected override void RenderCore(RenderContext ctx)
    {
        var normalized = Code.ReplaceLineEndings("\n");
        var lang = Language?.Trim();
        var fill = ctx.Layout.Fill(Expands(ctx));
        var wrap = ctx.Element("div", Key, fill).Class("site-code-wrap");
        wrap.Open();

        if (ShowCopy || !string.IsNullOrWhiteSpace(Title))
        {
            var bar = ctx.Child(new LayoutContext { BoundedWidth = true, TightWidth = true, BoundedHeight = false })
                .Element("div", null, (true, false)).Class("site-code-bar");
            bar.Open();
            var barItemCtx = ctx.Child(new LayoutContext { Parent = ParentKind.FlexRow, BoundedWidth = false, BoundedHeight = false });

            var left = barItemCtx.Element("div", null, (false, false)).Class("hw-row").Class("hw-ai-c").Style("gap", "8px");
            left.Open();
            if (!string.IsNullOrWhiteSpace(Title))
                RenderChild(Mono(Title).Class("site-code-title"), barItemCtx);
            RenderChild(Text(DisplayLanguage(lang)).Class("site-code-lang"), barItemCtx);
            left.Close();

            if (ShowCopy)
            {
                var copyWrap = barItemCtx.Element("div", null, (false, false)).Class("hw-row").Class("hw-ai-c");
                copyWrap.Open();
                var btn = barItemCtx.Element("button", null, (false, false))
                    .Class("site-copy-btn")
                    .Attr("type", "button")
                    .Attr("data-copy", normalized)
                    .Attr("data-copy-success", "Copied");
                btn.Open();
                RenderChild(Svg(14, 14, CopyIconNodes, viewBox: "0 0 16 16").Attr("aria-hidden", "true"), barItemCtx);
                RenderChild(Text("Copy").Class("site-copy-txt").Attr("data-copy-label", ""), barItemCtx);
                btn.Close();
                var live = barItemCtx.Element("span", null, (false, false))
                    .Class("site-sr")
                    .Attr("aria-live", "polite");
                live.Open();
                live.Close();
                copyWrap.Close();
            }

            bar.Close();
        }

        var preCtx = ctx.Child(new LayoutContext { BoundedWidth = true, TightWidth = true, BoundedHeight = false });
        var pre = preCtx.Element("pre", null, (true, false)).Class("site-code");
        pre.Open();

        var codeCtx = preCtx.Child(new LayoutContext { BoundedWidth = false, BoundedHeight = false });
        var codeEl = codeCtx.Element("code", null, (false, false));
        if (!string.IsNullOrWhiteSpace(lang)) codeEl.Attr("data-lang", lang);
        codeEl.Open();
        RenderTokens(normalized, lang, codeCtx);
        codeEl.Close();
        pre.Close();
        wrap.Close();
    }

    internal static void RenderTokens(string normalized, string? lang, RenderContext codeCtx)
    {
        switch (NormalizeLanguage(lang))
        {
            case "csharp":
                RenderCSharp(normalized, codeCtx);
                break;
            case "sh":
                RenderShell(normalized, codeCtx);
                break;
            case "css":
                RenderCss(normalized, codeCtx);
                break;
            case "xml":
                RenderXml(normalized, codeCtx);
                break;
            default:
                RenderChild(Text(normalized), codeCtx);
                break;
        }
    }

    public sealed record InlineHighlightedCode(string Code, string? Language) : Widget
    {
        protected override void RenderCore(RenderContext ctx)
        {
            var codeCtx = ctx.Child(new LayoutContext { BoundedWidth = false, BoundedHeight = false });
            var el = codeCtx.Element("code", Key, (false, false)).Class("site-sig-code");
            el.Open();
            RenderTokens(Code.ReplaceLineEndings("\n"), Language, codeCtx);
            el.Close();
        }
    }

    private static string NormalizeLanguage(string? lang) => lang?.ToLowerInvariant() switch
    {
        "cs" or "csharp" => "csharp",
        "sh" or "bash" or "shell" or "zsh" => "sh",
        "css" => "css",
        "xml" or "html" or "svg" or "csproj" => "xml",
        _ => "text",
    };

    private static string DisplayLanguage(string? lang) => lang?.ToLowerInvariant() switch
    {
        "cs" or "csharp" => "C#",
        "sh" or "bash" or "shell" or "zsh" => "Shell",
        "css" => "CSS",
        "xml" or "csproj" => "XML",
        "html" => "HTML",
        "svg" => "SVG",
        "text" or null or "" => "Output",
        _ => lang,
    };

    private static void RenderCSharp(string src, RenderContext ctx)
    {
        var plain = new StringBuilder();
        var i = 0;
        var len = src.Length;
        string? prevWord = null;
        var inAttribute = false;

        void FlushPlain()
        {
            if (plain.Length == 0) return;
            RenderChild(Text(plain.ToString()), ctx);
            plain.Clear();
        }

        void Emit(string token, string? cssClass)
        {
            if (cssClass is null)
            {
                plain.Append(token);
                return;
            }
            FlushPlain();
            RenderChild(Text(token).Class(cssClass), ctx);
        }

        while (i < len)
        {
            var c = src[i];

            if (c == '/' && i + 1 < len && src[i + 1] == '/')
            {
                var start = i;
                while (i < len && src[i] != '\n') i++;
                Emit(src[start..i], "tok-cmt");
                prevWord = null;
                inAttribute = false;
                continue;
            }

            if (c == '/' && i + 1 < len && src[i + 1] == '*')
            {
                var start = i;
                i += 2;
                while (i + 1 < len && !(src[i] == '*' && src[i + 1] == '/')) i++;
                i = i + 1 < len ? i + 2 : len;
                Emit(src[start..i], "tok-cmt");
                prevWord = null;
                continue;
            }

            if (TryReadRawString(src, ref i, out var rawLiteral))
            {
                Emit(rawLiteral, "tok-str");
                prevWord = null;
                continue;
            }

            if (TryReadQuotedString(src, ref i, out var strLiteral))
            {
                Emit(strLiteral, "tok-str");
                prevWord = null;
                continue;
            }

            if (c == '\'')
            {
                var start = i++;
                while (i < len)
                {
                    if (src[i] == '\\' && i + 1 < len) { i += 2; continue; }
                    if (src[i] == '\'') { i++; break; }
                    if (src[i] == '\n') break;
                    i++;
                }
                Emit(src[start..i], "tok-str");
                prevWord = null;
                continue;
            }

            if (char.IsAsciiDigit(c))
            {
                var start = i++;
                while (i < len && (char.IsAsciiLetterOrDigit(src[i]) || src[i] is '.' or '_')) i++;
                Emit(src[start..i], "tok-num");
                prevWord = null;
                continue;
            }

            if (c == '[')
            {
                var j = i - 1;
                while (j >= 0 && src[j] is ' ' or '\t') j--;
                inAttribute = j < 0 || src[j] is '\n' or '{' or ';' or ',' or '(' or ':';
                plain.Append(c);
                prevWord = "[";
                i++;
                continue;
            }

            if (c == ']')
            {
                inAttribute = false;
                plain.Append(c);
                prevWord = "]";
                i++;
                continue;
            }

            if (c == '\n') inAttribute = false;

            if (char.IsLetter(c) || c == '_')
            {
                var start = i++;
                while (i < len && (char.IsLetterOrDigit(src[i]) || src[i] == '_')) i++;
                var word = src[start..i];

                if (Keywords.Contains(word))
                {
                    Emit(word, "tok-kw");
                    prevWord = word;
                }
                else if (inAttribute && char.IsUpper(word[0]))
                {
                    Emit(word, "tok-attr");
                    prevWord = word;
                    inAttribute = false;
                }
                else if (KnownTypes.Contains(word) || IsLikelyType(word, prevWord, src, i))
                {
                    Emit(word, "tok-type");
                    prevWord = word;
                }
                else
                {
                    Emit(word, null);
                    prevWord = word;
                }
                continue;
            }

            plain.Append(c);
            if (!char.IsWhiteSpace(c)) prevWord = c.ToString();
            i++;
        }

        FlushPlain();
    }

    private static void RenderShell(string src, RenderContext ctx)
    {
        var plain = new StringBuilder();
        var i = 0;
        var len = src.Length;
        var expectCommand = true;

        void FlushPlain()
        {
            if (plain.Length == 0) return;
            RenderChild(Text(plain.ToString()), ctx);
            plain.Clear();
        }

        void Emit(string token, string? cssClass)
        {
            if (cssClass is null)
            {
                plain.Append(token);
                return;
            }
            FlushPlain();
            RenderChild(Text(token).Class(cssClass), ctx);
        }

        while (i < len)
        {
            var c = src[i];

            if (c == '#')
            {
                var start = i;
                while (i < len && src[i] != '\n') i++;
                Emit(src[start..i], "tok-cmt");
                continue;
            }

            if (c is '"' or '\'')
            {
                var quote = c;
                var start = i++;
                while (i < len)
                {
                    if (quote == '"' && src[i] == '\\' && i + 1 < len) { i += 2; continue; }
                    if (src[i] == quote) { i++; break; }
                    if (src[i] == '\n') break;
                    i++;
                }
                Emit(src[start..i], "tok-str");
                expectCommand = false;
                continue;
            }

            if (c == '\n' || c == ';')
            {
                plain.Append(c);
                expectCommand = true;
                i++;
                continue;
            }

            if (i + 1 < len && ((c == '&' && src[i + 1] == '&') || (c == '|' && src[i + 1] == '|')))
            {
                plain.Append(src, i, 2);
                expectCommand = true;
                i += 2;
                continue;
            }

            if (c == '|')
            {
                plain.Append(c);
                expectCommand = true;
                i++;
                continue;
            }

            if (char.IsWhiteSpace(c))
            {
                plain.Append(c);
                i++;
                continue;
            }

            var startTok = i;
            while (i < len && !char.IsWhiteSpace(src[i]) && src[i] is not (';' or '|' or '"' or '\'' or '#'))
            {
                if (i + 1 < len && src[i] == '&' && src[i + 1] == '&') break;
                i++;
            }
            var word = src[startTok..i];
            if (expectCommand)
            {
                var eq = word.IndexOf('=');
                if (eq > 0 && IsEnvIdent(word[..eq]))
                {
                    Emit(word[..eq], "tok-attr");
                    plain.Append('=');
                    Emit(word[(eq + 1)..], "tok-str");
                    continue;
                }
                Emit(word, ShellCommands.Contains(word) || word.EndsWith(".sh", StringComparison.Ordinal) ? "tok-kw" : null);
                expectCommand = false;
            }
            else if (word.StartsWith('-'))
            {
                Emit(word, "tok-type");
            }
            else
            {
                Emit(word, null);
            }
        }

        FlushPlain();

        static bool IsEnvIdent(string s) => s.All(ch => char.IsAsciiLetterOrDigit(ch) || ch == '_');
    }

    private static void RenderCss(string src, RenderContext ctx)
    {
        var plain = new StringBuilder();
        var i = 0;
        var len = src.Length;

        void FlushPlain()
        {
            if (plain.Length == 0) return;
            RenderChild(Text(plain.ToString()), ctx);
            plain.Clear();
        }

        void Emit(string token, string? cssClass)
        {
            if (cssClass is null) { plain.Append(token); return; }
            FlushPlain();
            RenderChild(Text(token).Class(cssClass), ctx);
        }

        while (i < len)
        {
            var c = src[i];
            if (c == '/' && i + 1 < len && src[i + 1] == '*')
            {
                var start = i;
                i += 2;
                while (i + 1 < len && !(src[i] == '*' && src[i + 1] == '/')) i++;
                i = i + 1 < len ? i + 2 : len;
                Emit(src[start..i], "tok-cmt");
                continue;
            }
            if (c is '"' or '\'')
            {
                var quote = c;
                var start = i++;
                while (i < len)
                {
                    if (src[i] == '\\' && i + 1 < len) { i += 2; continue; }
                    if (src[i] == quote) { i++; break; }
                    if (src[i] == '\n') break;
                    i++;
                }
                Emit(src[start..i], "tok-str");
                continue;
            }
            if (c == '@')
            {
                var start = i++;
                while (i < len && (char.IsAsciiLetterOrDigit(src[i]) || src[i] == '-')) i++;
                Emit(src[start..i], "tok-kw");
                continue;
            }
            if (c == '-' && i + 1 < len && src[i + 1] == '-')
            {
                var start = i;
                i += 2;
                while (i < len && (char.IsAsciiLetterOrDigit(src[i]) || src[i] is '-' or '_')) i++;
                Emit(src[start..i], "tok-type");
                continue;
            }
            if (c == '#' && i + 1 < len && Uri.IsHexDigit(src[i + 1]))
            {
                var start = i++;
                while (i < len && Uri.IsHexDigit(src[i])) i++;
                Emit(src[start..i], "tok-num");
                continue;
            }
            if (char.IsAsciiDigit(c))
            {
                var start = i++;
                while (i < len && (char.IsAsciiLetterOrDigit(src[i]) || src[i] is '.' or '%')) i++;
                Emit(src[start..i], "tok-num");
                continue;
            }
            plain.Append(c);
            i++;
        }

        FlushPlain();
    }

    private static void RenderXml(string src, RenderContext ctx)
    {
        var plain = new StringBuilder();
        var i = 0;
        var len = src.Length;
        var inTag = false;

        void FlushPlain()
        {
            if (plain.Length == 0) return;
            RenderChild(Text(plain.ToString()), ctx);
            plain.Clear();
        }

        void Emit(string token, string? cssClass)
        {
            if (cssClass is null) { plain.Append(token); return; }
            FlushPlain();
            RenderChild(Text(token).Class(cssClass), ctx);
        }

        while (i < len)
        {
            if (src.AsSpan(i).StartsWith("<!--", StringComparison.Ordinal))
            {
                var close = src.IndexOf("-->", i + 4, StringComparison.Ordinal);
                var end = close >= 0 ? close + 3 : len;
                Emit(src[i..end], "tok-cmt");
                i = end;
                continue;
            }

            var c = src[i];
            if (c == '<')
            {
                inTag = true;
                plain.Append('<');
                i++;
                if (i < len && src[i] == '/') { plain.Append('/'); i++; }
                var start = i;
                while (i < len && (char.IsAsciiLetterOrDigit(src[i]) || src[i] is '-' or '_' or ':')) i++;
                if (i > start) Emit(src[start..i], "tok-kw");
                continue;
            }
            if (c == '>')
            {
                inTag = false;
                plain.Append('>');
                i++;
                continue;
            }
            if (inTag && c is '"' or '\'')
            {
                var quote = c;
                var start = i++;
                while (i < len && src[i] != quote) i++;
                if (i < len) i++;
                Emit(src[start..i], "tok-str");
                continue;
            }
            if (inTag && (char.IsAsciiLetter(c) || c == '_'))
            {
                var start = i++;
                while (i < len && (char.IsAsciiLetterOrDigit(src[i]) || src[i] is '-' or '_' or ':')) i++;
                Emit(src[start..i], "tok-type");
                continue;
            }
            plain.Append(c);
            i++;
        }

        FlushPlain();
    }

    private static bool IsLikelyType(string word, string? prevWord, string src, int nextIndex)
    {
        if (word.Length == 0 || !char.IsUpper(word[0])) return false;
        if (prevWord is "class" or "record" or "struct" or "interface" or "enum" or "new" or ":") return true;
        var hasLower = false;
        foreach (var ch in word)
            if (char.IsLower(ch)) { hasLower = true; break; }
        if (!hasLower) return false;
        while (nextIndex < src.Length && src[nextIndex] == ' ') nextIndex++;
        return nextIndex >= src.Length || src[nextIndex] != '(';
    }

    private static bool TryReadRawString(string src, ref int i, out string literal)
    {
        var start = i;
        var pos = i;
        while (pos < src.Length && src[pos] == '$') pos++;
        var quotes = 0;
        while (pos < src.Length && src[pos] == '"') { quotes++; pos++; }
        if (quotes < 3)
        {
            literal = "";
            return false;
        }
        var closer = new string('"', quotes);
        var closeIdx = src.IndexOf(closer, pos, StringComparison.Ordinal);
        i = closeIdx >= 0 ? closeIdx + quotes : src.Length;
        literal = src[start..i];
        return true;
    }

    private static bool TryReadQuotedString(string src, ref int i, out string literal)
    {
        var start = i;
        var pos = i;
        var verbatim = false;
        if (pos < src.Length && src[pos] == '$') pos++;
        if (pos < src.Length && src[pos] == '@') { verbatim = true; pos++; }
        if (pos < src.Length && src[pos] == '$' && !verbatim) pos++;
        if (pos >= src.Length || src[pos] != '"')
        {
            literal = "";
            return false;
        }
        pos++;
        if (verbatim)
        {
            while (pos < src.Length)
            {
                if (src[pos] == '"')
                {
                    if (pos + 1 < src.Length && src[pos + 1] == '"') { pos += 2; continue; }
                    pos++;
                    break;
                }
                pos++;
            }
        }
        else
        {
            while (pos < src.Length)
            {
                if (src[pos] == '\\' && pos + 1 < src.Length) { pos += 2; continue; }
                if (src[pos] == '"') { pos++; break; }
                if (src[pos] == '\n') break;
                pos++;
            }
        }
        i = pos;
        literal = src[start..i];
        return true;
    }
}

