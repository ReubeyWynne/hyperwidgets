using System.Text;
using TextMateSharp.Grammars;
using TextMateSharp.Internal.Grammars.Reader;
using TextMateSharp.Internal.Themes.Reader;
using TextMateSharp.Internal.Types;
using TextMateSharp.Registry;
using TextMateSharp.Themes;

namespace Site.Docs;

/// <summary>Splits C#, CSS and XML into coloured runs with the TextMate grammars in <c>Grammars</c>.</summary>
public static class Highlighter
{
    // TextMateSharp compiles rules as it first meets them, so one thread tokenises at a time.
    private static readonly Lock Gate = new();
    private static readonly Registry Grammars = new(new EmbeddedGrammars());

    /// <param name="opening">A line that comes before <paramref name="code"/> and isn't returned. The C# grammar
    /// only recognises a property inside a type, so a lone member signature needs one.</param>
    public static List<(string Text, string? Class)> Highlight(string code, string scope, string? opening = null)
    {
        var runs = new List<(string, string?)>();
        var run = new StringBuilder();
        string? runClass = null;

        void Add(ReadOnlySpan<char> text, string? cssClass)
        {
            if (text.IsEmpty) return;
            if (cssClass != runClass) Flush();
            runClass = cssClass;
            run.Append(text);
        }

        void Flush()
        {
            if (run.Length > 0) runs.Add((run.ToString(), runClass));
            run.Clear();
        }

        lock (Gate)
        {
            var grammar = Grammars.LoadGrammar(scope);
            var state = opening is null ? null : grammar.TokenizeLine(opening, null, TimeSpan.FromSeconds(1)).RuleStack;
            var lines = code.Split('\n');
            for (var i = 0; i < lines.Length; i++)
            {
                if (i > 0) Add("\n", null);
                var line = lines[i];
                var result = grammar.TokenizeLine(line, state, TimeSpan.FromSeconds(1));
                state = result.RuleStack;
                var written = 0;
                foreach (var token in result.Tokens)
                {
                    var end = Math.Min(token.EndIndex, line.Length);
                    if (end <= written) continue;
                    Add(line.AsSpan(written, end - written), Classify(token.Scopes));
                    written = end;
                }
                // A line that runs out of time keeps the rest of its text without colour.
                Add(line.AsSpan(written), null);
            }
        }

        Flush();
        return runs;
    }

    /// <summary>Picks the class from the innermost scope that has one.</summary>
    private static string? Classify(IList<string> scopes)
    {
        for (var i = scopes.Count - 1; i >= 0; i--)
        {
            var scope = scopes[i];
            if (Is(scope, "comment")) return "tok-cmt";
            if (Is(scope, "meta.interpolation")) return null;
            if (Is(scope, "punctuation.definition.interpolation")) return null;
            if (Is(scope, "string") || Is(scope, "punctuation.definition.string")) return "tok-str";
            if (Is(scope, "constant.numeric") || Is(scope, "constant.other.color")
                || Is(scope, "keyword.other.unit")) return "tok-num";
            // The C# grammar gives user types "storage.type.cs" and keywords a longer name such as "storage.type.record.cs".
            if (Is(scope, "entity.name.type") || scope == "storage.type.cs"
                || Is(scope, "entity.other.attribute-name") || Is(scope, "variable.argument.css")) return "tok-type";
            if (Is(scope, "entity.name.tag")) return "tok-kw";
            if (Is(scope, "keyword.operator") && !scope.Contains(".expression.", StringComparison.Ordinal)) return null;
            if (Is(scope, "keyword") || Is(scope, "storage") || Is(scope, "constant.language")
                || Is(scope, "variable.language")) return "tok-kw";
        }
        return null;

        static bool Is(string scope, string prefix) => scope.StartsWith(prefix, StringComparison.Ordinal);
    }

    private sealed class EmbeddedGrammars : IRegistryOptions
    {
        public IRawGrammar? GetGrammar(string scopeName)
        {
            var stream = typeof(Highlighter).Assembly.GetManifestResourceStream($"Site.Grammars.{scopeName}.json");
            // A grammar can include others that the Site doesn't ship.
            if (stream is null) return null;
            using var reader = new StreamReader(stream);
            return GrammarReader.ReadGrammarSync(reader);
        }

        // The page's theme colours the classes, but the registry needs a theme object.
        public IRawTheme GetDefaultTheme()
        {
            using var reader = new StreamReader(new MemoryStream("""{"settings":[]}"""u8.ToArray()));
            return ThemeReader.ReadThemeSync(reader);
        }

        public IRawTheme? GetTheme(string scopeName) => null;

        public ICollection<string>? GetInjections(string scopeName) => null;
    }
}
