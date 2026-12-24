using System.Collections.Concurrent;
using System.Text;

namespace Site.Docs;

public sealed record CodeBlock(string Code, string? Language = null, bool ShowCopy = true, string? Title = null) : Widget
{
    private const int MaxCachedBlocks = 2048;
    private static readonly ConcurrentDictionary<(string Code, string Lang, string? Opening), Widget[]> TokenCache = new();

    private static readonly HashSet<string> ShellCommands =
    [
        "apt-get", "bash", "cat", "cd", "curl", "docker", "dotnet", "echo", "env", "export", "flyctl",
        "gh", "git", "grep", "ls", "mkdir", "node", "npm", "npx", "openssl", "python3", "rg", "rm",
        "sudo", "taskset", "test", "touch", "wrk"
    ];

    public static InlineHighlightedCode HighlightInline(string code, string language = "csharp") =>
        new InlineHighlightedCode(code, language);

    protected override (bool Width, bool Height) Expands(RenderContext ctx) => (true, false);

    protected override void RenderCore(RenderContext ctx)
    {
        var normalized = Code.ReplaceLineEndings("\n");
        var lang = Language?.Trim();
        RenderChild(Hyper.UI.Kit.CodeBlock(new HighlightedTokens(normalized, lang), normalized,
            DisplayLanguage(lang), ShowCopy, Title, Key), ctx);
    }

    private sealed record HighlightedTokens(string Code, string? Language) : Widget
    {
        protected override void RenderCore(RenderContext ctx) =>
            RenderTokens(Code, Language, ctx);
    }

    internal static void RenderTokens(string normalized, string? lang, RenderContext codeCtx, string? opening = null)
    {
        var normLang = NormalizeLanguage(lang);
        var key = (normalized, normLang, opening);
        if (!TokenCache.TryGetValue(key, out var widgets))
        {
            widgets = normLang switch
            {
                "csharp" => Highlight(normalized, "source.cs", opening),
                "sh" => LexShell(normalized),
                "css" => Highlight(normalized, "source.css"),
                "xml" => Highlight(normalized, "text.xml"),
                _ => [Text(normalized)],
            };
            if (TokenCache.Count < MaxCachedBlocks)
                TokenCache.TryAdd(key, widgets);
        }
        for (var i = 0; i < widgets.Length; i++)
            RenderChild(widgets[i], codeCtx);
    }

    public sealed record InlineHighlightedCode(string Code, string? Language) : Widget
    {
        protected override void RenderCore(RenderContext ctx)
        {
            var codeCtx = ctx.Child(new LayoutContext { BoundedWidth = false, BoundedHeight = false });
            var el = codeCtx.Element("code", Key, (false, false)).Class("site-sig-code");
            el.Open();
            // An inline block is a member signature from the API reference.
            RenderTokens(Code.ReplaceLineEndings("\n"), Language, codeCtx, opening: "class Member {");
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

    private static Widget[] Highlight(string code, string scope, string? opening = null) =>
        [.. Highlighter.Highlight(code, scope, opening).Select(run =>
            run.Class is null ? (Widget)Text(run.Text) : Text(run.Text).Class(run.Class))];

    private static Widget[] LexShell(string src)
    {
        var widgets = new List<Widget>();
        var plain = new StringBuilder();
        var i = 0;
        var len = src.Length;
        var expectCommand = true;

        void FlushPlain()
        {
            if (plain.Length == 0) return;
            widgets.Add(Text(plain.ToString()));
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
            widgets.Add(Text(token).Class(cssClass));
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
        return [.. widgets];

        static bool IsEnvIdent(string s) => s.All(ch => char.IsAsciiLetterOrDigit(ch) || ch == '_');
    }
}
