using System.Text.Json;
using Site;
using Site.Layouts;

namespace Hyper.Tests;

public sealed class ThemeExportTests
{
    [Fact]
    public void ExportsPresetAndPairedColours()
    {
        using var vars = JsonDocument.Parse("""{"--ui-accent":["#123456","#abcdef"]}""");
        var definition = SiteUi.Skins.Single(skin => skin.Name == "warm").Definition;

        Assert.Equal($"var warm = {definition};\n\nvar mine = warm.Named(\"mine\")\n    .With(Colors.Accent, \"#123456\", \"#abcdef\");",
            ThemeExport.Generate("warm", vars.RootElement));
    }

    [Fact]
    public void ExportsEditedRoleSizeWithoutChangingWeight()
    {
        using var vars = JsonDocument.Parse("""{"--ui-headline-size":"42px"}""");

        Assert.Equal("var mine = Drafting.Theme.Named(\"mine\")\n    .With(TextRoles.Headline, Length.Px(42), Drafting.Theme.Text[TextRoles.Headline].Weight);",
            ThemeExport.Generate("drafting", vars.RootElement));
    }

    [Fact]
    public void ExportsEditedRoleWeightWithoutChangingSize()
    {
        using var vars = JsonDocument.Parse("""{"--ui-headline-weight":"800"}""");

        Assert.Equal("var mine = Drafting.Theme.Named(\"mine\")\n    .With(TextRoles.Headline, Drafting.Theme.Text[TextRoles.Headline].Size, FontWeight.W800);",
            ThemeExport.Generate("drafting", vars.RootElement));
    }

    [Fact]
    public void ExportsMotionAndCustomRatio()
    {
        using var vars = JsonDocument.Parse("""{"--ui-motion-style":"Fluid","--site-layout-hero-ratio":"5 / 2"}""");

        Assert.Equal("var mine = Drafting.Theme.Named(\"mine\")\n    .With(MotionStyles.Fluid)\n    .With(SiteLayoutTokens.SiteHeroRatio, \"5 / 2\");",
            ThemeExport.Generate("drafting", vars.RootElement));
    }
    [Fact]
    public void ExportsSemanticPresets()
    {
        using var vars = JsonDocument.Parse("""{"--ui-label":"mono","--ui-indicator":"fill"}""");
        Assert.Equal("var mine = Drafting.Theme.Named(\"mine\")\n    .UseMonoLabels()\n    .UseRuleIndicators(false);",
            ThemeExport.Generate("drafting", vars.RootElement));
    }
}
