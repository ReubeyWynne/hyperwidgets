using System.Collections.Immutable;
using System.Text;
using System.Text.RegularExpressions;

namespace Hyper;

/// <summary>Immutable defaults and CSS for one package.</summary>
public sealed class StyleContract
{
    public StyleContract(string name, ThemeData defaults, IEnumerable<StyleContract>? dependencies = null, string? css = null)
        : this(false, name, defaults, dependencies, css) { }

    internal StyleContract(bool builtIn, string name, ThemeData defaults, IEnumerable<StyleContract>? dependencies = null, string? css = null, Type? adjacentOwner = null)
    {
        ArgumentNullException.ThrowIfNull(defaults);
        if (!Regex.IsMatch(name, @"\A[a-z][a-z0-9]*(?:\.[a-z][a-z0-9]*)+\z"))
            throw new ArgumentException("Use a lowercase dotted package namespace.", nameof(name));
        if (!builtIn && name.StartsWith("hyper.", StringComparison.Ordinal))
            throw new ArgumentException("The hyper namespace is reserved.", nameof(name));
        Name = name;
        Prefix = TokenName(name, "role")[..^4];
        Defaults = defaults;
        Dependencies = dependencies?.ToImmutableArray() ?? [];
        Css = css;
        if (adjacentOwner is not null)
        {
            var assembly = adjacentOwner.Assembly;
            var resource = assembly.GetName().Name + ".Hyper.Adjacent.";
            using var bundle = assembly.GetManifestResourceStream(resource + "css")
                ?? throw new InvalidOperationException($"Missing adjacent CSS resource '{resource}css'.");
            using var reader = new StreamReader(bundle);
            embeddedCss = reader.ReadToEnd();

            using var manifest = assembly.GetManifestResourceStream(resource + "sources");
            if (manifest is not null)
            {
                using var sources = new StreamReader(manifest);
                sourceFiles = sources.ReadToEnd().Split('\n', StringSplitOptions.RemoveEmptyEntries);
            }
        }
    }

    /// <summary>Declares the Kit contract, which extends the existing Core roles.</summary>
    internal static StyleContract DeclareKit(ThemeData defaults, string css, Type adjacentOwner) =>
        new(true, "hyper.kit", defaults, [HyperStyles.Contract], css, adjacentOwner);

    /// <summary>Declares a package whose assembly bundles the CSS listed in its project manifest.</summary>
    public static StyleContract Adjacent(string name, ThemeData defaults, Type owner,
        IEnumerable<StyleContract>? dependencies = null) =>
        new(false, name, defaults, dependencies, adjacentOwner: owner ?? throw new ArgumentNullException(nameof(owner)));

    public string Name { get; }
    public ThemeData Defaults { get; }
    public ImmutableArray<StyleContract> Dependencies { get; }
    internal string Prefix { get; }
    private string? Css { get; }
    private readonly string? embeddedCss;
    private readonly string[] sourceFiles = [];
    internal bool HasDevelopmentSources => sourceFiles.Length > 0;

    internal void AppendCss(StringBuilder output, bool development)
    {
        output.Append(Css);
        if (!development || !HasDevelopmentSources)
        {
            output.Append(embeddedCss);
            return;
        }

        try
        {
            var liveCss = new StringBuilder();
            foreach (var file in sourceFiles)
                liveCss.Append(File.ReadAllText(file).Replace("\r\n", "\n").TrimEnd()).Append('\n');
            output.Append(liveCss);
        }
        catch (IOException)
        {
            // Debug builds can run away from their source checkout.
            output.Append(embeddedCss);
        }
        catch (UnauthorizedAccessException)
        {
            output.Append(embeddedCss);
        }
    }

    public static string TokenName(string package, string local)
    {
        if (!Regex.IsMatch(package, @"\A[a-z][a-z0-9]*(?:\.[a-z][a-z0-9]*)+\z") ||
            !Regex.IsMatch(local, @"\A[a-z][a-z0-9]*(?:-[a-z0-9]+)*\z"))
            throw new ArgumentException("Invalid package or local role name.");

        return package switch
        {
            "hyper.core" => "hw-" + local,
            "hyper.kit" => "ui-" + local,
            _ => package.Replace('.', '_') + "__" + local,
        };
    }
}

public sealed partial record ThemeData
{
    public bool Includes(StyleContract contract) => Contracts.Contains(contract);

    internal ImmutableArray<StyleContract> Contracts { get; private init; } = [];


    public ThemeData Include(StyleContract contract)
    {
        var path = new HashSet<StyleContract>();
        return Include(this, contract);

        ThemeData Include(ThemeData theme, StyleContract item)
        {
            if (theme.Contracts.Contains(item)) return theme;
            if (!path.Add(item)) throw new InvalidOperationException($"Style contract dependency cycle at '{item.Name}'.");
            if (theme.Contracts.Any(existing => existing.Name == item.Name))
                throw new InvalidOperationException($"Two style contracts own '{item.Name}'.");

            foreach (var dependency in item.Dependencies.OrderBy(x => x.Name, StringComparer.Ordinal))
                theme = Include(theme, dependency);

            path.Remove(item);
            if (theme.Contracts.Any(existing => existing.Name == item.Name))
                throw new InvalidOperationException($"Two style contracts own '{item.Name}'.");
            return theme with
            {
                Contracts = theme.Contracts.Add(item),
                Colors = item.Defaults.Colors.SetItems(theme.Colors),
                Values = item.Defaults.Values.SetItems(theme.Values),
                Text = item.Defaults.Text.SetItems(theme.Text),
            };
        }
    }

    internal IEnumerable<StyleContract> OrderedContracts()
    {
        var seen = new HashSet<StyleContract>();
        foreach (var item in Contracts.OrderBy(c => c.Name, StringComparer.Ordinal))
            foreach (var dependency in Visit(item))
                yield return dependency;

        IEnumerable<StyleContract> Visit(StyleContract item)
        {
            if (!seen.Add(item)) yield break;
            foreach (var dependency in item.Dependencies.OrderBy(c => c.Name, StringComparer.Ordinal))
                foreach (var entry in Visit(dependency))
                    yield return entry;
            yield return item;
        }
    }

    internal void ValidateContracts(IReadOnlyList<ThemeData> scopes)
    {
        var claims = new Dictionary<string, (Token Token, string Owner)>(StringComparer.Ordinal);

        foreach (var contract in OrderedContracts())
        {
            var defaults = contract.Defaults;
            Check(defaults.Colors.Keys, Colors, contract.Name);
            Check(defaults.Values.Keys, Values, contract.Name);
            Check(defaults.Text.Keys, Text, contract.Name);
            foreach (var (property, role, _) in Entries(defaults))
            {
                // Kit's full legacy theme also supplies values for roles already owned by Core.
                if (contract.Name == "hyper.kit" && claims.TryGetValue(property, out var core) &&
                    core.Owner == "hyper.core" && core.Token == role)
                    continue;

                if (!role.Name.StartsWith(contract.Prefix, StringComparison.Ordinal) ||
                    !Regex.IsMatch(role.Name[contract.Prefix.Length..], @"\A[a-z][a-z0-9]*(?:-[a-z0-9]+)*\z"))
                    throw new InvalidOperationException($"Package '{contract.Name}' cannot declare role '{role.Name}'.");

                if (property is "--hw-bg" or "--hw-fg" or "--hw-edge-color" ||
                    !claims.TryAdd(property, (role, contract.Name)))
                    throw new InvalidOperationException($"Duplicate or reserved CSS property '{property}' in '{contract.Name}'.");
            }
        }

        ValidateValues(this);
        foreach (var scope in scopes) ValidateValues(With(scope));

        void ValidateValues(ThemeData theme)
        {
            var properties = new Dictionary<string, (Token Role, string[] Values)>(StringComparer.Ordinal);
            foreach (var (property, role, values) in Entries(theme))
            {
                if (property is "--hw-bg" or "--hw-fg" or "--hw-edge-color")
                    throw new InvalidOperationException($"Reserved CSS property '{property}'.");
                if (!properties.TryAdd(property, (role, values)))
                    throw new InvalidOperationException($"Conflicting theme property '{property}'.");
                if (claims.TryGetValue(property, out var claim) && claim.Token != role)
                    throw new InvalidOperationException($"Wrong kind or identity for '{property}' in '{claim.Owner}'.");
                if (!claims.ContainsKey(property) && Contracts.Any(contract =>
                    role.Name.StartsWith(contract.Prefix, StringComparison.Ordinal)))
                    throw new InvalidOperationException($"Undeclared role '{role.Name}' in a registered package namespace.");
            }

            var done = new HashSet<string>(StringComparer.Ordinal);
            var pending = new HashSet<string>(StringComparer.Ordinal);
            foreach (var property in properties.Keys) Visit(property);

            void Visit(string property)
            {
                if (done.Contains(property)) return;
                if (!pending.Add(property)) throw new InvalidOperationException($"Theme alias cycle at '{property}'.");
                var (role, values) = properties[property];
                foreach (var value in values)
                {
                    var match = Regex.Match(value.Trim(), @"\Avar\(\s*(--[a-z0-9_-]+)\s*\)\z");
                    if (!match.Success) continue; // CSS expressions and fallbacks are authored values, not typed aliases.
                    var target = match.Groups[1].Value;
                    if (!properties.TryGetValue(target, out var entry) || role.GetType() != entry.Role.GetType() ||
                        (role is TextRole && property.EndsWith("-size", StringComparison.Ordinal) != target.EndsWith("-size", StringComparison.Ordinal)))
                        throw new InvalidOperationException($"Role '{property}' refers to missing or incompatible role '{target}'.");
                    Visit(target);
                }

                pending.Remove(property);
                done.Add(property);
            }
        }
    }

    private static IEnumerable<(string Property, Token Role, string[] Values)> Entries(ThemeData theme)
    {
        foreach (var (role, (light, dark)) in theme.Colors)
            yield return (role.Property, role, dark is null ? [light] : [light, dark]);
        foreach (var (role, value) in theme.Values)
        {
            if (role is ColorToken or TextRole)
                throw new InvalidOperationException($"Role '{role.Name}' is stored in the wrong theme map.");
            yield return (role.Property, role, [value]);
        }
        foreach (var (role, value) in theme.Text)
        {
            yield return (role.Property + "-size", role, [value.Size.Css]);
            yield return (role.Property + "-weight", role, [value.Weight.Css]);
        }
    }

    private static void Check<TKey, TValue>(IEnumerable<TKey> keys, ImmutableDictionary<TKey, TValue> values, string owner)
        where TKey : notnull
    {
        foreach (var key in keys)
            if (!values.ContainsKey(key))
                throw new InvalidOperationException($"'{owner}' requires missing theme entry '{key}'.");
    }

}

/// <summary>Core role defaults for a host that does not include Kit.</summary>
public static class HyperStyles
{
    public static DurationToken MotionDuration { get; } = new("hw-motion-duration");
    public static StyleContract Contract { get; } = new(true, "hyper.core",
        ThemeData.Default
            .With(MotionDuration, TimeSpan.FromMilliseconds(150))
            .With(MotionRole.Press.Timing, "70ms ease")
            .With(MotionRole.Release.Timing, "110ms ease")
            .With(MotionRole.Hover.Timing, "110ms ease")
            .With(MotionRole.Enter.Timing, "160ms ease-out")
            .With(MotionRole.Exit.Timing, "120ms ease-in")
            .With(MotionRole.Reposition.Timing, "200ms ease"));
}
