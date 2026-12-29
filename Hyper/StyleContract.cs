using System.Collections.Immutable;
using System.Text;
using System.Text.RegularExpressions;

namespace Hyper;

public enum Edge { None, Hairline, RuleBlock, RuleStart, RuleEnd }
public enum Corners { Square, Soft, Pill }
public enum Elevation { Flat, Raised }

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

    internal IEnumerable<string> Classes()
    {
        if (Fill is { } fill) yield return FillClass(fill);
        if (Ink is { } ink) yield return InkClass(ink);
        if (Edge is { } edge) yield return "hw-edge-" + edge;
        if (Corners is { } corners) yield return "hw-corners-" + corners;
        if (Elevation is { } elevation) yield return "hw-elevation-" + elevation;
    }

    private static string FillClass(StyleFill fill) => "hw-fill-" + (fill.Role?.Name ?? "_none");
    private static string InkClass(StyleInk ink) => "hw-ink-" + (ink.Role?.Name ?? "_inherit");

    internal IEnumerable<(string Class, string Css)> Rules()
    {
        if (Fill is { } fill)
            yield return (FillClass(fill), "--hw-bg:" + (fill.Role?.Var ?? "transparent") + ";background-color:var(--hw-bg);");
        if (Ink is { } ink)
            yield return (InkClass(ink), "--hw-fg:" + (ink.Role?.Var ?? "initial") + ";color:var(--hw-fg,inherit);");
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
            yield return ("hw-edge-" + edge, "border:0;" + (property is null ? "" : property + ":1px solid var(--hw-edge-color,currentColor);"));
        }
        if (Corners is { } corners)
            yield return ("hw-corners-" + corners, "border-radius:" + (corners switch
            {
                Hyper.Corners.Square => "0",
                Hyper.Corners.Soft => "var(--hw-radius-lg)",
                Hyper.Corners.Pill => "9999px",
                _ => throw new ArgumentOutOfRangeException(nameof(Corners)),
            }) + ";");
        if (Elevation is { } elevation)
            yield return ("hw-elevation-" + elevation, "box-shadow:" + (elevation switch
            {
                Hyper.Elevation.Flat => "none",
                Hyper.Elevation.Raised => "0 3px 12px #0003",
                _ => throw new ArgumentOutOfRangeException(nameof(Elevation)),
            }) + ";");
    }
}

/// <summary>A named root appearance slot bound to a component class.</summary>
public sealed record StyleSlot(string Name, string RootClass);

/// <summary>Immutable defaults, root slots and CSS for one package.</summary>
public sealed class StyleContract
{
    public StyleContract(string name, ThemeData defaults, IEnumerable<StyleContract>? dependencies = null, string? css = null)
    {
        if (!Regex.IsMatch(name, @"\A[a-z][a-z0-9]*(?:\.[a-z][a-z0-9]*)+\z"))
            throw new ArgumentException("Use a lowercase dotted package namespace.", nameof(name));
        Name = name;
        Defaults = defaults;
        Dependencies = dependencies?.ToImmutableArray() ?? [];
        Css = css;
    }

    public string Name { get; }
    public ThemeData Defaults { get; }
    public ImmutableArray<StyleContract> Dependencies { get; }
    internal string? Css { get; }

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
        foreach (var contract in Contracts)
        {
            Check(contract.Defaults.Colors.Keys, Colors, contract.Name);
            Check(contract.Defaults.Values.Keys, Values, contract.Name);
            Check(contract.Defaults.Text.Keys, Text, contract.Name);
            Check(contract.Defaults.Recipes.Keys, Recipes, contract.Name);
        }
        if (Values.Keys.Any(key => key is ColorToken or TextRole))
            throw new InvalidOperationException("A colour or text role cannot be stored as an untyped theme value.");
        foreach (var scope in scopes.Where(x => x.IsValueScope))
        {
            Check(scope.Colors.Keys, Colors, scope.Name!);
            Check(scope.Values.Keys, Values, scope.Name!);
            Check(scope.Text.Keys, Text, scope.Name!);
        }

        var aliases = Values.Where(x => x.Key is LengthToken or FontToken or DurationToken)
            .ToDictionary(x => x.Key.Property, x => (x.Key, x.Value), StringComparer.Ordinal);
        foreach (var start in aliases.Keys)
        {
            var visited = new HashSet<string>(StringComparer.Ordinal);
            var current = start;
            while (aliases.TryGetValue(current, out var entry))
            {
                if (!visited.Add(current)) throw new InvalidOperationException($"Theme alias cycle at '{current}'.");
                var match = Regex.Match(entry.Value, @"\Avar\((--[a-z0-9_-]+)\)\z");
                if (!match.Success) break;
                current = match.Groups[1].Value;
                if (!aliases.TryGetValue(current, out var target) || target.Key.GetType() != entry.Key.GetType())
                    throw new InvalidOperationException($"Role '{entry.Key.Name}' refers to missing or incompatible role '{current}'.");
            }
        }
    }

    private static void Check<TKey, TValue>(IEnumerable<TKey> keys, ImmutableDictionary<TKey, TValue> values, string owner)
        where TKey : notnull
    {
        foreach (var key in keys)
            if (!values.ContainsKey(key))
                throw new InvalidOperationException($"'{owner}' requires missing theme entry '{key}'.");
    }

    internal void AppendAppearance(StringBuilder css)
    {
        var tokens = Colors.Keys.Cast<Token>().Concat(Values.Keys).Concat(Text.Keys);
        var properties = new HashSet<string>(StringComparer.Ordinal);
        foreach (var token in tokens)
            foreach (var property in token is TextRole ? new[] { token.Property + "-size", token.Property + "-weight" } : [token.Property])
                if (!properties.Add(property))
                    throw new InvalidOperationException($"Conflicting theme property '{property}'.");

        css.Append("@layer hw.theme{\n");
        foreach (var (slot, style) in Recipes.OrderBy(x => x.Key.Name, StringComparer.Ordinal))
        {
            if (!Regex.IsMatch(slot.RootClass, @"\A[a-z][a-z0-9-]*\z"))
                throw new InvalidOperationException($"Invalid root class for '{slot.Name}'.");
            Validate(style.Fill?.Role, slot);
            Validate(style.Ink?.Role, slot);
            css.Append('.').Append(slot.RootClass).Append('{');
            foreach (var rule in style.Rules()) css.Append(rule.Css);
            css.Append("}\n");
        }
        css.Append("}\n@layer hw.caller{\n");
        var choices = Colors.Keys.SelectMany(role => new[] { new Style(Fill: role), new Style(Ink: role) })
            .Concat([new Style(Fill: StyleFill.None), new Style(Ink: StyleInk.Inherit)])
            .Concat(Enum.GetValues<Edge>().Select(x => new Style(Edge: x)))
            .Concat(Enum.GetValues<Corners>().Select(x => new Style(Corners: x)))
            .Concat(Enum.GetValues<Elevation>().Select(x => new Style(Elevation: x)));
        foreach (var rule in choices.SelectMany(x => x.Rules()).OrderBy(x => x.Class, StringComparer.Ordinal))
            css.Append('.').Append(rule.Class).Append('{').Append(rule.Css).Append("}\n");
        css.Append("}\n");

        void Validate(ColorToken? role, StyleSlot slot)
        {
            if (role is not null && !Colors.ContainsKey(role))
                throw new InvalidOperationException($"Slot '{slot.Name}' refers to missing colour '{role.Name}'.");
        }
    }
}


public static class StyleModifiers
{
    public static Widget Appearance(this Widget widget, Style style) =>
        widget.Class(string.Join(' ', style.Classes()));
}

/// <summary>Core role defaults for a host that does not include Kit.</summary>
public static class HyperStyles
{
    public static DurationToken MotionDuration { get; } = new("hw-motion-duration");
    public static StyleContract Contract { get; } = new("hyper.core",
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
