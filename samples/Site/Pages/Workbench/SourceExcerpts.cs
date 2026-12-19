using System.Reflection;

namespace Site.Pages;

/// <summary>
/// Reads the code of an example from the source file that runs it, so the code pane cannot drift from the example.
/// A block of the file starts at a line that says <c>// excerpt: name</c> and ends at <c>// end excerpt</c>.
/// </summary>
public static class SourceExcerpts
{
    private const string Start = "// excerpt: ";
    private const string End = "// end excerpt";
    private static readonly Dictionary<string, string> Cache = [];

    /// <summary>The lines of the named block in a file under <c>Pages/Workbench</c>, without the common indentation.</summary>
    public static string Read(string file, string name)
    {
        var key = file + "#" + name;
        lock (Cache)
        {
            if (Cache.TryGetValue(key, out var cached)) return cached;
            var source = Load(file);
            var lines = new List<string>();
            var inside = false;
            foreach (var line in source.ReplaceLineEndings("\n").Split('\n'))
            {
                var trimmed = line.Trim();
                if (!inside) inside = trimmed == Start + name;
                else if (trimmed == End) break;
                else lines.Add(line);
            }
            if (lines.Count == 0) throw new InvalidOperationException($"{file} has no excerpt called '{name}'.");
            var indent = lines.Where(l => l.Trim().Length > 0).Min(l => l.Length - l.TrimStart().Length);
            return Cache[key] = string.Join("\n", lines.Select(l => l.Length >= indent ? l[indent..] : l.TrimStart())).TrimEnd();
        }
    }

    private static readonly Lazy<string> SiteSource = new(() => Load("SiteUi.cs").ReplaceLineEndings("\n"));

    public static string ThemeDefinition(string name)
    {
        var source = SiteSource.Value;
        var start = source.IndexOf($"AppTheme.Named(\"{name}\")", StringComparison.Ordinal);
        if (start < 0) throw new InvalidOperationException($"No theme definition for '{name}'.");
        var end = source.IndexOf(';', start);
        return "Drafting.Theme" + source[(start + "AppTheme".Length)..end]
            .Replace("\n        ", "\n    ", StringComparison.Ordinal);
    }

    /// <summary>The path of a file, for the link beside the code.</summary>
    public static string PathOf(string file) => file == "SiteUi.cs" ? "samples/Site/SiteUi.cs" : "samples/Site/Pages/Workbench/" + file;

    private static string Load(string file)
    {
        using var stream = typeof(SourceExcerpts).Assembly.GetManifestResourceStream("Site.Source." + file)
            ?? throw new InvalidOperationException($"The source file {file} is not embedded.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
