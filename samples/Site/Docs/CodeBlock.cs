using System.Text;

namespace Site.Docs;

public sealed record CodeBlock(string Code, string? Language = null) : Widget
{
    private static readonly HashSet<string> Keywords =
    [
        "abstract", "and", "as", "async", "await", "base", "bool", "break", "by", "case", "catch", "char",
        "checked", "class", "const", "continue", "decimal", "default", "delegate", "do", "double", "else",
        "enum", "false", "file", "finally", "fixed", "float", "for", "foreach", "from", "get", "global",
        "goto", "if", "implicit", "in", "init", "int", "interface", "internal", "is", "lock", "long",
        "namespace", "new", "not", "null", "object", "operator", "or", "out", "override", "params",
        "partial", "private", "protected", "public", "readonly", "record", "ref", "required", "return",
        "scoped", "sealed", "select", "set", "short", "sizeof", "static", "string", "struct", "switch",
        "this", "throw", "true", "try", "typeof", "uint", "ulong", "unchecked", "unsafe", "ushort",
        "using", "var", "virtual", "void", "volatile", "when", "where", "while", "with", "yield"
    ];

    private static readonly HashSet<string> KnownTypes =
    [
        "Alignment", "Axis", "BorderSide", "Breakpoint", "Brightness", "ChoiceOption", "ClientSignals",
        "Color", "ColorToken", "Colors", "Command", "Component", "CrossAxisAlignment", "DataColumn",
        "DateOnly", "DateTime", "DateTimeOffset", "Density", "DialogClosedBy", "Drafting", "EdgeInsets",
        "EventModifiers", "Events", "Expr", "FetchPriority", "FontToken", "FontWeight", "Guid",
        "HeadingLevel", "HttpContext", "HttpRequest", "HyperOptions", "IAsyncEnumerable", "IResult",
        "IRoute", "ImageLoading", "ImageSource", "InputType", "JsonSerializerContext", "KeywordToken",
        "Length", "LengthToken", "LinkNavigation", "Lock", "MainAxisAlignment", "MainAxisSize",
        "MenuItem", "Page", "PageMetadata", "Patch", "PictureSource", "Radius", "Region", "RegionLoad",
        "RenderContext", "Result", "Signal", "Signals", "SiteHeroLayout", "SiteLink", "Space", "Status",
        "StreamRequest", "String", "Task", "TextRole", "TextRoles", "TextSpan", "TextStyle", "TextStyles",
        "ThemeData", "TimeOnly", "TimeSpan", "Tokens", "UploadedFile", "Uri", "ValueTask", "Widget"
    ];

    protected override (bool Width, bool Height) Expands(RenderContext ctx) => (true, false);

    protected override void RenderCore(RenderContext ctx)
    {
        var fill = ctx.Layout.Fill(Expands(ctx));
        var pre = ctx.Element("pre", Key, fill).Class("site-code");
        pre.Open();

        var codeCtx = ctx.Child(new LayoutContext { BoundedWidth = false, BoundedHeight = false });
        var codeEl = codeCtx.Element("code", null, (false, false));
        if (!string.IsNullOrWhiteSpace(Language)) codeEl.Attr("data-lang", Language.Trim());
        codeEl.Open();

        if (IsCSharp(Language))
            RenderCSharp(Code.ReplaceLineEndings("\n"), codeCtx);
        else
            RenderChild(Text(Code.ReplaceLineEndings("\n")), codeCtx);

        codeEl.Close();
        pre.Close();
    }

    private static bool IsCSharp(string? lang) =>
        string.Equals(lang?.Trim(), "cs", StringComparison.OrdinalIgnoreCase)
        || string.Equals(lang?.Trim(), "csharp", StringComparison.OrdinalIgnoreCase);

    private static void RenderCSharp(string src, RenderContext ctx)
    {
        var plain = new StringBuilder();
        var i = 0;
        var len = src.Length;
        string? prevWord = null;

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

            // Line comment
            if (c == '/' && i + 1 < len && src[i + 1] == '/')
            {
                var start = i;
                while (i < len && src[i] != '\n') i++;
                Emit(src[start..i], "tok-cmt");
                prevWord = null;
                continue;
            }

            // Block comment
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

            // Raw string literal """...""" or $"""..."""
            if (TryReadRawString(src, ref i, out var rawLiteral))
            {
                Emit(rawLiteral, "tok-str");
                prevWord = null;
                continue;
            }

            // Verbatim or interpolated string: @"...", $"...", $@"...", @$"..."
            if (TryReadQuotedString(src, ref i, out var strLiteral))
            {
                Emit(strLiteral, "tok-str");
                prevWord = null;
                continue;
            }

            // Char literal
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

            // Identifier / keyword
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
        var quoteStart = pos;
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
