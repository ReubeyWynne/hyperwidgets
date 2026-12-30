using System.Collections.Immutable;
using System.Text;
using System.Text.RegularExpressions;

namespace Hyper;

public enum Edge { None, Hairline, RuleBlock, RuleStart, RuleEnd }
public enum Corners { Square, Soft, Pill }
public enum Elevation { Flat }

public readonly record struct StyleFill(ColorToken? Role)
{
    public static StyleFill None => default;
    public static implicit operator StyleFill(ColorToken role) => new(role);
}

public readonly record struct StyleInk(ColorToken? Role)
{
    public static StyleInk Inherit => default;
    public static implicit operator StyleInk(ColorToken role) => new(role);
}

/// <summary>A finite appearance value for an element's existing root.</summary>
public readonly record struct Style(StyleFill? Fill = null, StyleInk? Ink = null, Edge? Edge = null,
    Corners? Corners = null, Elevation? Elevation = null)
{
    public Style Merge(Style other) => new(other.Fill ?? Fill, other.Ink ?? Ink, other.Edge ?? Edge,
        other.Corners ?? Corners, other.Elevation ?? Elevation);

    internal IEnumerable<string> Declarations()
    {
        if (Fill is { } fill)
            yield return "--hw-bg:" + (fill.Role?.Var ?? "transparent") + ";background-color:var(--hw-bg);";
        if (Ink is { } ink)
            yield return "--hw-fg:" + (ink.Role?.Var ?? "initial") + ";color:var(--hw-fg,inherit);";
        if (Edge is { } edge)
        {
            var property = edge switch
            {
                Hyper.Edge.None => null,
                Hyper.Edge.Hairline => "border",
                Hyper.Edge.RuleBlock => "border-block",
                Hyper.Edge.RuleStart => "border-block-start",
                Hyper.Edge.RuleEnd => "border-block-end",
                _ => throw new ArgumentOutOfRangeException(nameof(Edge)),
            };
            yield return "border:0;" + (property is null ? "" : property + ":1px solid var(--hw-edge-color,currentColor);");
        }
        if (Corners is { } corners)
            yield return "border-radius:" + (corners switch
            {
                Hyper.Corners.Square => "0",
                Hyper.Corners.Soft => "var(--hw-radius-lg)",
                Hyper.Corners.Pill => "9999px",
                _ => throw new ArgumentOutOfRangeException(nameof(Corners)),
            }) + ";";
        if (Elevation is { } elevation)
            yield return "box-shadow:" + (elevation switch
            {
                Hyper.Elevation.Flat => "none",
                _ => throw new ArgumentOutOfRangeException(nameof(Elevation)),
            }) + ";";
    }
}

/// <summary>A named root appearance slot bound to a component class.</summary>
public sealed record StyleSlot(string Name, string RootClass);

/// <summary>Immutable defaults, root slots and CSS for one package.</summary>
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
    public static StyleContract DeclareKit(ThemeData defaults, string css, Type adjacentOwner) =>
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
    public ImmutableDictionary<StyleSlot, Style> Recipes { get; private init; } =
        ImmutableDictionary<StyleSlot, Style>.Empty;

    internal bool IsValueScope { get; init; }
    public bool Includes(StyleContract contract) => Contracts.Contains(contract);

    internal ImmutableArray<StyleContract> Contracts { get; private init; } = [];

    public ThemeData With(StyleSlot slot, Style recipe) => this with { Recipes = Recipes.SetItem(slot, recipe) };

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
                Recipes = item.Defaults.Recipes.SetItems(theme.Recipes),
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
        var slots = new Dictionary<string, StyleSlot>(StringComparer.Ordinal);
        var selectors = new HashSet<string>(StringComparer.Ordinal);

        foreach (var contract in OrderedContracts())
        {
            var defaults = contract.Defaults;
            Check(defaults.Colors.Keys, Colors, contract.Name);
            Check(defaults.Values.Keys, Values, contract.Name);
            Check(defaults.Text.Keys, Text, contract.Name);
            Check(defaults.Recipes.Keys, Recipes, contract.Name);
            foreach (var (property, role, _) in Entries(defaults))
            {
                // Kit retains its existing references to Core roles and supplies the legacy Core motion defaults.
                if (contract.Name == "hyper.kit" && role.Name.StartsWith("hw-", StringComparison.Ordinal))
                {
                    if (claims.TryGetValue(property, out var core) && core.Owner == "hyper.core" && core.Token == role)
                        continue;
                    if (!role.Name.StartsWith("hw-motion-", StringComparison.Ordinal))
                        throw new InvalidOperationException($"Kit role '{role.Name}' must use the existing Core identity.");
                }
                else if (!role.Name.StartsWith(contract.Prefix, StringComparison.Ordinal) ||
                    !Regex.IsMatch(role.Name[contract.Prefix.Length..], @"\A[a-z][a-z0-9]*(?:-[a-z0-9]+)*\z"))
                    throw new InvalidOperationException($"Package '{contract.Name}' cannot declare role '{role.Name}'.");

                if (property is "--hw-bg" or "--hw-fg" or "--hw-edge-color" ||
                    !claims.TryAdd(property, (role, contract.Name)))
                    throw new InvalidOperationException($"Duplicate or reserved CSS property '{property}' in '{contract.Name}'.");
            }
            foreach (var slot in defaults.Recipes.Keys)
            {
                if (!slot.Name.StartsWith(contract.Name + ":", StringComparison.Ordinal) ||
                    !Regex.IsMatch(slot.Name[(contract.Name.Length + 1)..], @"\A[a-z][a-z0-9]*(?:-[a-z0-9]+)*\z"))
                    throw new InvalidOperationException($"Package '{contract.Name}' cannot declare slot '{slot.Name}'.");
                if (!slots.TryAdd(slot.Name, slot) || !selectors.Add(slot.RootClass))
                    throw new InvalidOperationException($"Duplicate recipe slot or root class for '{slot.Name}'.");
            }
        }

        foreach (var slot in Recipes.Keys)
            if (!slots.TryGetValue(slot.Name, out var declared) || declared != slot)
                throw new InvalidOperationException($"Unknown theme slot '{slot.Name}'.");

        ValidateValues(this);
        foreach (var scope in scopes.Where(x => x.IsValueScope))
        {
            foreach (var (property, role, _) in Entries(scope))
                if (!claims.TryGetValue(property, out var claim) || claim.Token != role)
                    throw new InvalidOperationException($"Scope '{scope.Name}' uses unknown or incompatible role '{role.Name}'.");
            ValidateValues(With(scope));
        }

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

    internal void AppendRecipes(StringBuilder css)
    {
        css.Append("@layer hw.theme{\n");
        foreach (var (slot, style) in Recipes.OrderBy(x => x.Key.Name, StringComparer.Ordinal))
        {
            if (!Regex.IsMatch(slot.RootClass, @"\A[a-z][a-z0-9-]*\z"))
                throw new InvalidOperationException($"Invalid root class for '{slot.Name}'.");
            Validate(style.Fill?.Role, slot);
            Validate(style.Ink?.Role, slot);
            css.Append('.').Append(slot.RootClass).Append('{');
            foreach (var declaration in style.Declarations()) css.Append(declaration);
            css.Append("}\n");
        }
        css.Append("}\n");

        void Validate(ColorToken? role, StyleSlot slot)
        {
            if (role is not null && !Colors.ContainsKey(role))
                throw new InvalidOperationException($"Slot '{slot.Name}' refers to missing colour '{role.Name}'.");
        }
    }
}


/// <summary>Core role defaults for a host that does not include Kit.</summary>
public static class HyperStyles
{
    public static DurationToken MotionDuration { get; } = new("hw-motion-duration");
    public static StyleContract Contract { get; } = new(true, "hyper.core",
        ThemeData.Default.With(MotionDuration, TimeSpan.FromMilliseconds(150)));
}

/// <summary>A named value-only palette.</summary>
public sealed record ThemeValues
{
    internal ThemeData Data { get; private init; }
    private ThemeValues(ThemeData data) => Data = data;

    public static ThemeValues Named(string name) => new(new ThemeData().Named(name) with { IsValueScope = true });
    public ThemeValues With(ColorToken role, string light, string dark) => new(Data.With(role, light, dark));
    public ThemeValues With(LengthToken role, Length value) => new(Data.With(role, value));
    public ThemeValues With(FontToken role, string value) => new(Data.With(role, value));
    public ThemeValues With(TextRole role, Length size, FontWeight weight) => new(Data.With(role, size, weight));
    public ThemeValues With(DurationToken role, TimeSpan value) => new(Data.With(role, value));
}
