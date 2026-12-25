using Hyper;

namespace Site.Pages;

/// <summary>
/// Clockwork House's colours and repeated sizes. Each one is a CSS variable, which the typed styles and
/// Clockwork.css both read, so a value changes in one place.
/// </summary>
public static class ClockworkPalette
{
    public static readonly ColorToken Soot = new("cw-soot");
    public static readonly ColorToken Night = new("cw-night");
    public static readonly ColorToken Dusk = new("cw-dusk");
    public static readonly ColorToken Walnut = new("cw-walnut");
    public static readonly ColorToken Oak = new("cw-oak");
    public static readonly ColorToken Umber = new("cw-umber");
    public static readonly ColorToken Brass = new("cw-brass");
    public static readonly ColorToken BrassDim = new("cw-brass-dim");
    public static readonly ColorToken Gold = new("cw-gold");
    public static readonly ColorToken Amber = new("cw-amber");
    public static readonly ColorToken AmberLit = new("cw-amber-lit");
    public static readonly ColorToken Parchment = new("cw-parchment");
    public static readonly ColorToken Linen = new("cw-linen");
    public static readonly ColorToken Cream = new("cw-cream");
    public static readonly ColorToken Ink = new("cw-ink");
    public static readonly ColorToken Starlight = new("cw-starlight");
    public static readonly ColorToken Candle = new("cw-candle");
    public static readonly ColorToken Shade = new("cw-shade");
    public static readonly ColorToken Alarm = new("cw-alarm");
    public static readonly ColorToken AlarmText = new("cw-alarm-text");
    public static readonly ColorToken Ruby = new("cw-ruby");
    public static readonly ColorToken RubyDeep = new("cw-ruby-deep");
    public static readonly ColorToken Jade = new("cw-jade");
    public static readonly ColorToken JadeDeep = new("cw-jade-deep");
    public static readonly ColorToken Topaz = new("cw-topaz");
    public static readonly ColorToken TopazDeep = new("cw-topaz-deep");
    public static readonly ColorToken Go = new("cw-go");
    public static readonly ColorToken Cool = new("cw-cool");
    public static readonly ColorToken Ember = new("cw-ember");
    public static readonly ColorToken Lamplight = new("cw-lamplight");
    public static readonly ColorToken Steel = new("cw-steel");
    public static readonly ColorToken Fern = new("cw-fern");
    public static readonly ColorToken Danger = new("cw-danger");
    public static readonly ColorToken Loam = new("cw-loam");
    public static readonly ColorToken Clay = new("cw-clay");
    public static readonly ColorToken Gilt = new("cw-gilt");

    public static readonly LengthToken Hairline = new("cw-hairline");
    public static readonly LengthToken Corner = new("cw-corner");
    public static readonly LengthToken CornerWide = new("cw-corner-wide");
    public static readonly LengthToken Control = new("cw-control");
    public static readonly LengthToken RainNearX = new("cw-rain-near-x");
    public static readonly LengthToken RainNearY = new("cw-rain-near-y");
    public static readonly LengthToken RainFarX = new("cw-rain-far-x");
    public static readonly LengthToken RainFarY = new("cw-rain-far-y");
    /// <summary>13px, the smallest text on the page's controls.</summary>
    public static readonly LengthToken ChromeText = new("cw-chrome-text");
    public static readonly FontToken Serif = new("cw-serif");
    public static readonly KeywordToken Snap = new("cw-snap");
    public static readonly KeywordToken Quick = new("cw-quick");

    public static ThemeData AddTo(ThemeData theme) => theme
        .With(Soot, "#100c09")
        .With(Night, "#050814")
        .With(Dusk, "#0a1122")
        .With(Walnut, "#1c1611")
        .With(Oak, "#2b2118")
        .With(Umber, "#3a2a16")
        .With(Brass, "#b88b43")
        .With(BrassDim, "#8c7040")
        .With(Gold, "#f2d28a")
        .With(Amber, "#d4a24c")
        .With(AmberLit, "#e5b864")
        .With(Parchment, "#f3e5c5")
        .With(Linen, "#d8c7a6")
        .With(Cream, "#fdf3d4")
        .With(Ink, "#14100b")
        .With(Starlight, "#dbeafe")
        .With(Candle, "#fef3c7")
        .With(Shade, "#000000")
        .With(Alarm, "#d9534f")
        .With(AlarmText, "#fecaca")
        .With(Ruby, "#ee9692")
        .With(RubyDeep, "#9b2a2a")
        .With(Jade, "#86dfd0")
        .With(JadeDeep, "#23786d")
        .With(Topaz, "#f7d98b")
        .With(TopazDeep, "#b8741e")
        .With(Go, "#4ade80")
        .With(Cool, "#7dd3fc")
        .With(Ember, "#ff8030")
        .With(Lamplight, "#ffd98a")
        .With(Steel, "#3a3f4a")
        .With(Fern, "#4adeaf")
        .With(Danger, "#dc2626")
        .With(Loam, "#1d1511")
        .With(Clay, "#8c6846")
        .With(Gilt, "#e8c474")
        .With(Hairline, Length.Cqi(0.08))
        .With(Corner, Length.Cqi(0.15))
        .With(CornerWide, Length.Cqi(0.22))
        .With(Control, Length.Cqi(2.5))
        .With(RainNearX, Length.Cqi(6.1))
        .With(RainNearY, Length.Cqi(17.2))
        .With(RainFarX, Length.Cqi(9.2))
        .With(RainFarY, Length.Cqi(25.8))
        .With(ChromeText, Length.Rem(0.8125))
        .With(Serif, "Georgia, 'Palatino Linotype', 'Book Antiqua', serif")
        .With(Snap, "140ms")
        .With(Quick, "240ms");
}
