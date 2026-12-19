using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;

namespace Site.Layouts;

public static class ThemeExport
{
    private enum ValueKind { Colour, Font, Length, Keyword, Ratio, Role, Motion }

    private sealed record TokenSpec(string Member, ValueKind Kind);

    private static readonly KeyValuePair<string, TokenSpec>[] Schema =
    [
        Entry(Colors.Canvas), Entry(Colors.Surface), Entry(Colors.SurfaceSubtle), Entry(Colors.SurfaceRaised),
        Entry(Colors.Ink), Entry(Colors.InkMuted), Entry(Colors.InkSubtle), Entry(Colors.Border), Entry(Colors.BorderStrong),
        Entry(Colors.Accent), Entry(Colors.OnAccent), Entry(Colors.AccentSoft), Entry(Colors.Focus), Entry(Colors.Primary),
        Entry(Colors.OnPrimary), Entry(Colors.Success), Entry(Colors.Warning), Entry(Colors.Danger),
        Entry(Tokens.Sans), Entry(Tokens.Heading), Entry(Tokens.Mono),
        Entry(TextRoles.Display), Entry(TextRoles.Headline), Entry(TextRoles.Title), Entry(TextRoles.Body), Entry(TextRoles.Small),
        Entry(Tokens.ControlHeight), Entry(Tokens.ControlPadding), Entry(Tokens.TouchTarget), Entry(Tokens.CardPadding),
        Entry(Tokens.CornerShape), Entry(Tokens.PanelStyle), Entry(Tokens.LabelStyle), Entry(Tokens.IndicatorStyle),
        Entry(CoreTokens.RadiusSm), Entry(CoreTokens.RadiusMd), Entry(CoreTokens.RadiusLg),
        Entry(CoreTokens.SpaceXs), Entry(CoreTokens.SpaceSm), Entry(CoreTokens.SpaceMd), Entry(CoreTokens.SpaceLg), Entry(CoreTokens.SpaceXl),
        Entry(MotionStyles.Profile, ValueKind.Motion),
        Entry(Tokens.SiteMeasure), Entry(Tokens.SiteGutter), Entry(Tokens.SiteSectionPadding), Entry(Tokens.SiteGap), Entry(Tokens.SiteGalleryMinimum),
        Entry(Tokens.SiteHeroRatio, ValueKind.Ratio), Entry(Tokens.SiteOverlayRatio, ValueKind.Ratio), Entry(Tokens.SiteGalleryRatio, ValueKind.Ratio),
    ];

    private static readonly HashSet<string> Keywords = new(StringComparer.Ordinal)
    {
        "round", "squircle", "bevel", "scoop", "notch", "square", "boxed", "ruled", "plain", "mono", "rule", "fill"
    };

    private static readonly HashSet<string> MotionProfiles = new(StringComparer.Ordinal)
    {
        "Precise", "Fluid", "Instant", "Gentle", "Relaxed", "Mechanical"
    };

    public static void MapThemeExport(this WebApplication app) =>
        app.MapPost("/api/theme/export", ExportAsync).WithMetadata(new RequestSizeLimitAttribute(32_768));

    private static async Task<IResult> ExportAsync(HttpRequest request)
    {
        using var document = await JsonDocument.ParseAsync(request.Body, cancellationToken: request.HttpContext.RequestAborted);
        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object
            || !root.TryGetProperty("theme", out var themeElement)
            || themeElement.ValueKind != JsonValueKind.String
            || !root.TryGetProperty("vars", out var varsElement)
            || varsElement.ValueKind != JsonValueKind.Object)
            return Results.BadRequest();

        var theme = themeElement.GetString() ?? "drafting";
        var skin = SiteUi.Skins.FirstOrDefault(item => item.Name == theme);
        if (skin is null) return Results.BadRequest();

        return Results.Text(Generate(theme, varsElement), "text/plain; charset=utf-8", Encoding.UTF8);
    }

    public static string Generate(string theme, JsonElement vars)
    {
        var skin = SiteUi.Skins.First(item => item.Name == theme);
        var preset = theme == "drafting" ? null : theme;
        var lines = new List<string>();
        var baseName = preset ?? "Drafting.Theme";
        if (preset is not null)
        {
            lines.Add($"var {preset} = {skin.Definition};");
            if (!HasKnownValue(vars))
                return lines[0];
            lines.Add(string.Empty);
        }

        lines.Add($"var mine = {baseName}.Named(\"mine\")");
        foreach (var pair in Schema)
        {
            if (pair.Value.Kind == ValueKind.Role)
            {
                var role = FormatRole(pair.Key, pair.Value, vars, baseName);
                if (role is not null) lines.Add("    .With(" + pair.Value.Member + ", " + role + ")");
                continue;
            }
            if (!vars.TryGetProperty(pair.Key, out var value)) continue;
            var formatted = Format(pair.Key, pair.Value, value, vars, baseName);
            if (formatted is not null)
                lines.Add(pair.Value.Kind == ValueKind.Motion
                    ? "    .With(" + formatted + ")"
                    : "    .With(" + pair.Value.Member + ", " + formatted + ")");
        }

        return string.Join('\n', lines) + ";";
    }

    private static bool HasKnownValue(JsonElement vars) => Schema.Any(pair =>
        pair.Value.Kind == ValueKind.Role
            ? vars.TryGetProperty(pair.Key + "-size", out _) || vars.TryGetProperty(pair.Key + "-weight", out _)
            : vars.TryGetProperty(pair.Key, out var value) && value.ValueKind is JsonValueKind.String or JsonValueKind.Array);

    private static string? Format(string property, TokenSpec spec, JsonElement value, JsonElement vars, string baseName)
    {
        switch (spec.Kind)
        {
            case ValueKind.Colour:
                if (value.ValueKind != JsonValueKind.Array || value.GetArrayLength() != 2) return null;
                var light = ReadString(value[0]);
                var dark = ReadString(value[1]);
                return light is not null && dark is not null ? $"{Literal(light)}, {Literal(dark)}" : null;
            case ValueKind.Font:
                var font = ReadString(value);
                return font is null ? null : Literal(font);
            case ValueKind.Keyword:
                var keyword = ReadString(value);
                return keyword is not null && Keywords.Contains(keyword) ? Literal(keyword) : null;
            case ValueKind.Ratio:
                var ratio = ReadString(value);
                return ratio is not null && IsRatio(ratio) ? Literal(ratio) : null;
            case ValueKind.Motion:
                var profile = ReadString(value);
                return profile is not null && MotionProfiles.Contains(profile) ? $"MotionStyles.{profile}" : null;
            case ValueKind.Length:
                return ReadPixels(value, out var pixels) ? $"Length.Px({pixels})" : null;
            case ValueKind.Role:
                return FormatRole(property, spec, vars, baseName);
            default:
                return null;
        }
    }

    private static string? FormatRole(string property, TokenSpec spec, JsonElement vars, string baseName)
    {
        var sizeKey = property + "-size";
        var weightKey = property + "-weight";
        var hasSize = vars.TryGetProperty(sizeKey, out var sizeElement);
        var hasWeight = vars.TryGetProperty(weightKey, out var weightElement);
        if (!hasSize && !hasWeight) return null;

        var original = $"{baseName}.Text[{spec.Member}].";
        var size = hasSize && ReadPixels(sizeElement, out var pixels) ? $"Length.Px({pixels})" : original + "Size";
        var weight = original + "Weight";
        if (hasWeight && ReadString(weightElement) is { } weightText
            && int.TryParse(weightText, NumberStyles.None, CultureInfo.InvariantCulture, out var weightValue)
            && weightValue is >= 100 and <= 900 && weightValue % 100 == 0)
            weight = "FontWeight.W" + weightValue.ToString(CultureInfo.InvariantCulture);
        return size + ", " + weight;
    }

    private static bool ReadPixels(JsonElement value, out string pixels)
    {
        pixels = string.Empty;
        var raw = ReadString(value);
        if (raw is null) return false;
        if (raw.EndsWith("px", StringComparison.Ordinal)) raw = raw[..^2];
        if (!double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out var number)
            || !double.IsFinite(number)) return false;
        pixels = number.ToString("G", CultureInfo.InvariantCulture);
        return true;
    }

    private static bool IsRatio(string value)
    {
        var slash = value.IndexOf('/');
        if (slash < 0 || value.IndexOf('/', slash + 1) >= 0) return false;
        return PositiveInteger(value.AsSpan(0, slash)) && PositiveInteger(value.AsSpan(slash + 1));
    }

    private static bool PositiveInteger(ReadOnlySpan<char> value) =>
        int.TryParse(value.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var number) && number > 0;

    private static string? ReadString(JsonElement value) =>
        value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static string Literal(string value) => JsonSerializer.Serialize(value);

    private static KeyValuePair<string, TokenSpec> Entry(ColorToken token,
        [CallerArgumentExpression(nameof(token))] string member = "") => Entry(token, ValueKind.Colour, member);

    private static KeyValuePair<string, TokenSpec> Entry(FontToken token,
        [CallerArgumentExpression(nameof(token))] string member = "") => Entry(token, ValueKind.Font, member);

    private static KeyValuePair<string, TokenSpec> Entry(LengthToken token,
        [CallerArgumentExpression(nameof(token))] string member = "") => Entry(token, ValueKind.Length, member);

    private static KeyValuePair<string, TokenSpec> Entry(KeywordToken token,
        [CallerArgumentExpression(nameof(token))] string member = "") => Entry(token, ValueKind.Keyword, member);

    private static KeyValuePair<string, TokenSpec> Entry(TextRole token,
        [CallerArgumentExpression(nameof(token))] string member = "") => Entry(token, ValueKind.Role, member);

    private static KeyValuePair<string, TokenSpec> Entry(Token token, ValueKind kind,
        [CallerArgumentExpression(nameof(token))] string member = "") =>
        new(token.Property, new TokenSpec(member, kind));
}
