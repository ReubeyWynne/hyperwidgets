using System.Globalization;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;

namespace Site.Layouts;

public static class ThemeExport
{
    public static void MapThemeExport(this WebApplication app) =>
        app.MapPost("/api/theme/export", (JsonElement request) =>
        {
            if (request.ValueKind != JsonValueKind.Object ||
                !request.TryGetProperty("theme", out var name) || name.ValueKind != JsonValueKind.String ||
                !request.TryGetProperty("vars", out var vars) || vars.ValueKind != JsonValueKind.Object ||
                !Skins.Any(s => s.Name == name.GetString()))
                return Results.BadRequest();

            return Results.Text(Generate(name.GetString()!, vars));
        }).WithMetadata(new RequestSizeLimitAttribute(32_768));

    public static string Generate(string theme, JsonElement vars)
    {
        var skin = Skins.First(s => s.Name == theme);
        var basis = skin.Theme is null ? "Drafting.Theme" : skin.Name;
        var lines = new List<string>();
        foreach (var (token, member) in SiteSettingsDialog.Schema)
        {
            var property = token.Property;
            if (token is TextRole)
            {
                var size = Pixels(Read(property + "-size"));
                var weight = Read(property + "-weight");
                var validWeight = weight is [>= '1' and <= '9', '0', '0'];
                if (size is null && !validWeight) continue;
                var original = $"{basis}.Text[{member}]";
                var fontWeight = validWeight ? $"FontWeight.W{weight}" : original + ".Weight";
                lines.Add($"    .With({member}, {size ?? original + ".Size"}, {fontWeight})");
                continue;
            }
            if (!vars.TryGetProperty(property, out var value)) continue;
            if (token == MotionStyles.Profile)
            {
                var profile = Read(property);
                if (Profiles.Any(p => p.Values[MotionStyles.Profile] == profile))
                    lines.Add($"    .With(MotionStyles.{profile})");
                continue;
            }
            if (token == SiteSettingsDialog.LabelStyle || token == SiteSettingsDialog.IndicatorStyle)
            {
                var setting = Read(property);
                if (token == SiteSettingsDialog.LabelStyle && setting is "mono" or "plain")
                    lines.Add(setting == "mono" ? "    .UseMonoLabels()" : "    .UseMonoLabels(false)");
                if (token == SiteSettingsDialog.IndicatorStyle && setting is "rule" or "fill")
                    lines.Add(setting == "rule" ? "    .UseRuleIndicators()" : "    .UseRuleIndicators(false)");
                continue;
            }
            var argument = token switch
            {
                ColorToken when value.ValueKind == JsonValueKind.Array && value.GetArrayLength() == 2 &&
                    value[0].ValueKind == JsonValueKind.String && value[1].ValueKind == JsonValueKind.String =>
                    $"{Quote(value[0])}, {Quote(value[1])}",
                LengthToken => Pixels(Read(property)),
                _ when value.ValueKind == JsonValueKind.String => Quote(value),
                _ => null,
            };
            if (argument is not null) lines.Add($"    .With({member}, {argument})");
        }

        var preset = skin.Theme is null ? "" : $"var {basis} = {skin.Definition};";
        if (lines.Count == 0 && preset.Length > 0) return preset;
        lines.Insert(0, $"var mine = {basis}.Named(\"mine\")");
        if (preset.Length > 0) lines.Insert(0, preset + "\n");
        return string.Join('\n', lines) + ";";

        string? Read(string key) =>
            vars.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
    }

    private static string Quote(JsonElement value) => JsonSerializer.Serialize(value.GetString()!, SiteJson.Default.String);

    private static string? Pixels(string? raw) =>
        raw is not null && raw.EndsWith("px", StringComparison.Ordinal) &&
        double.TryParse(raw.AsSpan(0, raw.Length - 2), NumberStyles.Float, CultureInfo.InvariantCulture, out var pixels) &&
        double.IsFinite(pixels) ? FormattableString.Invariant($"Length.Px({pixels})") : null;
}
