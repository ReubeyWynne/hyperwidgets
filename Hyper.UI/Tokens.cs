namespace Hyper.UI;

/// <summary>
/// The kit's colour tokens. Pass them wherever a <see cref="Color"/> goes, such as <c>Container(color: Colors.Surface)</c>.
/// Canvas, Ink and Focus are Hyper's own core tokens, so the page reset and the focus ring use the kit's values.
/// </summary>
public static class Colors
{
    /// <summary>The page background.</summary>
    public static ColorToken Canvas => CoreTokens.Canvas;

    /// <summary>The main text colour.</summary>
    public static ColorToken Ink => CoreTokens.Ink;

    /// <summary>The focus ring.</summary>
    public static ColorToken Focus => CoreTokens.Focus;

    /// <summary>Cards, panels and fields.</summary>
    public static ColorToken Surface { get; } = new("ui-surface", CoreTokens.Ink);

    /// <summary>Wells, hovered rows and inputs.</summary>
    public static ColorToken SurfaceSubtle { get; } = new("ui-surface-subtle", CoreTokens.Ink);

    /// <summary>Popovers, menus, dialogs and sheets.</summary>
    public static ColorToken SurfaceRaised { get; } = new("ui-surface-raised", CoreTokens.Ink);

    public static ColorToken InkMuted { get; } = new("ui-ink-muted");
    public static ColorToken InkSubtle { get; } = new("ui-ink-subtle");

    /// <summary>Hairline rules and quiet borders.</summary>
    public static ColorToken Border { get; } = new("ui-border");

    /// <summary>Field borders and the borders that high-contrast mode uses everywhere.</summary>
    public static ColorToken BorderStrong { get; } = new("ui-border-strong");

    public static ColorToken OnPrimary { get; } = new("ui-on-primary");

    /// <summary>The main action. In Drafting it is the ink colour, so the accent stays rare.</summary>
    public static ColorToken Primary { get; } = new("ui-primary", OnPrimary);

    public static ColorToken OnAccent { get; } = new("ui-on-accent");

    /// <summary>The one focal colour: the active nav rule, links, the focus ring and accent buttons.</summary>
    public static ColorToken Accent { get; } = new("ui-accent", OnAccent);

    /// <summary>A quiet tint of the accent, derived in the browser from Accent and Surface.</summary>
    public static ColorToken AccentSoft { get; } = new("ui-accent-soft", CoreTokens.Ink);

    public static ColorToken Success { get; } = new("ui-success");
    public static ColorToken Warning { get; } = new("ui-warning");
    public static ColorToken Danger { get; } = new("ui-danger");
}

/// <summary>The kit's text roles. <see cref="TextStyles"/> offers a preset for each one.</summary>
public static class TextRoles
{
    public static TextRole Display { get; } = new("ui-display");
    public static TextRole Headline { get; } = new("ui-headline");
    public static TextRole Title { get; } = new("ui-title");
    public static TextRole Body => CoreTokens.Body;
    public static TextRole Small { get; } = new("ui-small");
}

/// <summary>The kit's other tokens: fonts, control sizes and the structural choices that set a look apart.</summary>
public static class Tokens
{
    public static FontToken Sans => CoreTokens.FontFamily;
    public static FontToken Mono { get; } = new("ui-font-mono");
    public static FontToken Heading { get; } = new("ui-font-heading");

    /// <summary>The height of buttons and fields under a fine pointer, such as a mouse.</summary>
    public static LengthToken ControlHeight { get; } = new("ui-control-h");

    /// <summary>The smallest hit target under a coarse pointer, such as a finger. Controls grow to it.</summary>
    public static LengthToken TouchTarget { get; } = new("ui-touch-target");

    /// <summary>The inline padding of buttons and fields.</summary>
    public static LengthToken ControlPadding { get; } = new("ui-control-px");

    /// <summary>The padding of cards and panels.</summary>
    public static LengthToken CardPadding { get; } = new("ui-card-pad");

    /// <summary>The maximum width of centred site content, including the gutters.</summary>
    public static LengthToken SiteMeasure { get; } = new("ui-site-measure");

    /// <summary>The spacing at the inline edges of centred site content.</summary>
    public static LengthToken SiteGutter { get; } = new("ui-site-gutter");

    /// <summary>The block spacing of site sections and the footer.</summary>
    public static LengthToken SiteSectionPadding { get; } = new("ui-site-section-pad");

    /// <summary>The gap between split hero columns and between gallery items.</summary>
    public static LengthToken SiteGap { get; } = new("ui-site-gap");

    /// <summary>The smallest gallery column before the gallery uses fewer columns.</summary>
    public static LengthToken SiteGalleryMinimum { get; } = new("ui-site-gallery-min");

    /// <summary>The aspect ratio of images in a split hero.</summary>
    public static KeywordToken SiteHeroRatio { get; } = new("ui-site-hero-ratio");

    /// <summary>The preferred aspect ratio of an overlay hero. Longer content can make it taller.</summary>
    public static KeywordToken SiteOverlayRatio { get; } = new("ui-site-overlay-ratio");

    /// <summary>The aspect ratio of gallery images.</summary>
    public static KeywordToken SiteGalleryRatio { get; } = new("ui-site-gallery-ratio");

    /// <summary>
    /// How micro-labels look: <c>mono</c> for monospace capitals, or <c>plain</c>. The kit's CSS reads it with a
    /// container style query, so a scoped theme can change it.
    /// </summary>
    /// <remarks>
    /// A style query reads the value of the parent element. A keyword token set by <c>Theme</c> therefore changes the
    /// elements inside the themed element, not the themed element itself. The same holds for every keyword token.
    /// </remarks>
    public static KeywordToken LabelStyle { get; } = new("ui-label");

    /// <summary>How the active navigation item shows: <c>rule</c> for a line at its edge, or <c>fill</c>.</summary>
    public static KeywordToken IndicatorStyle { get; } = new("ui-indicator");

    /// <summary>
    /// How cards look: <c>boxed</c> with a border on every side, or <c>ruled</c> with rules above and below only.
    /// To change one card, put the theme on an element around the card, not on the card itself.
    /// </summary>
    public static KeywordToken PanelStyle { get; } = new("ui-panel");

    /// <summary>
    /// The shape of the corners that the radius tokens round: <c>round</c>, <c>squircle</c>, <c>bevel</c>, <c>scoop</c>,
    /// <c>notch</c> or <c>square</c>. Browsers without CSS <c>corner-shape</c> keep round corners. Unlike the
    /// style-query tokens, this one is inherited, so a <c>Theme</c> on a card changes that card.
    /// </summary>
    public static KeywordToken CornerShape { get; } = new("ui-corner-shape");
}

/// <summary>Text style presets for the kit's text roles. They extend <see cref="TextStyle"/>, so app code writes <c>TextStyle.Title</c>.</summary>
public static class TextStyles
{
    extension(TextStyle)
    {
        public static TextStyle Display => DisplayStyle;
        public static TextStyle Headline => HeadlineStyle;
        public static TextStyle Title => TitleStyle;
        public static TextStyle Body => BodyStyle;
        public static TextStyle Small => SmallStyle;

        /// <summary>Secondary text: the body role in the muted ink colour.</summary>
        public static TextStyle Muted => MutedStyle;
    }

    private static readonly TextStyle DisplayStyle = new() { Role = TextRoles.Display };
    private static readonly TextStyle HeadlineStyle = new() { Role = TextRoles.Headline };
    private static readonly TextStyle TitleStyle = new() { Role = TextRoles.Title };
    private static readonly TextStyle BodyStyle = new() { Role = TextRoles.Body };
    private static readonly TextStyle SmallStyle = new() { Role = TextRoles.Small };
    private static readonly TextStyle MutedStyle = new(Color: Colors.InkMuted);
}
