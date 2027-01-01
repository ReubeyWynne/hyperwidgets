using Hyper;

namespace SampleMarketing;

public static class SiteLayoutTokens
{
    /// <summary>The maximum width of centred site content, including the gutters.</summary>
    public static LengthToken SiteMeasure { get; } = new("site-layout-measure");

    /// <summary>The spacing at the inline edges of centred site content.</summary>
    public static LengthToken SiteGutter { get; } = new("site-layout-gutter");

    /// <summary>The block spacing of site sections and the footer.</summary>
    public static LengthToken SiteSectionPadding { get; } = new("site-layout-section-pad");

    /// <summary>The gap between split hero columns and between gallery items.</summary>
    public static LengthToken SiteGap { get; } = new("site-layout-gap");

    /// <summary>The smallest gallery column before the gallery uses fewer columns.</summary>
    public static LengthToken SiteGalleryMinimum { get; } = new("site-layout-gallery-min");

    /// <summary>The aspect ratio of images in a split hero.</summary>
    public static KeywordToken SiteHeroRatio { get; } = new("site-layout-hero-ratio");

    /// <summary>The preferred aspect ratio of an overlay hero. Longer content can make it taller.</summary>
    public static KeywordToken SiteOverlayRatio { get; } = new("site-layout-overlay-ratio");

    /// <summary>The aspect ratio of gallery images.</summary>
    public static KeywordToken SiteGalleryRatio { get; } = new("site-layout-gallery-ratio");

    internal static ThemeData WithDefaults(ThemeData theme) => theme
        .With(SiteMeasure, Length.Rem(72))
        .With(SiteGutter, Length.Clamp(Length.Rem(1), Length.Vi(4), Length.Rem(3)))
        .With(SiteSectionPadding, Length.Clamp(Length.Rem(2), Length.Vi(5), Length.Rem(5)))
        .With(SiteGap, Length.Clamp(Length.Rem(1), Length.Vi(3), Length.Rem(2)))
        .With(SiteGalleryMinimum, Length.Rem(15))
        .With(SiteHeroRatio, "4 / 3")
        .With(SiteOverlayRatio, "21 / 9")
        .With(SiteGalleryRatio, "4 / 3");
}
