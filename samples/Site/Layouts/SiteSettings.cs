using SampleMarketing;
using System.Runtime.CompilerServices;

namespace Site.Layouts;

public sealed partial record SiteSettingsDialog : Component
{
    internal static readonly KeywordToken LabelStyle = new("ui-label");
    internal static readonly KeywordToken IndicatorStyle = new("ui-indicator");

    private static readonly Signal<string> Section = new("_skinSection");
    private static readonly Signal<bool> CodeVisible = new("_skinCodeVisible");

    private sealed record Control(Widget View, Token? Token = null, string Member = "")
    {
        public static implicit operator Control(Widget view) => new(view);
    }

    private sealed record Group(string Name, params Control[] Controls);

    private static readonly GridTrack FlexibleTrack = GridTrack.MinMax(GridTrack.Fixed(Length.Zero), GridTrack.Fraction());
    private static readonly GridTrack[] SettingTracks = [
        FlexibleTrack,
        GridTrack.Repeat(2, GridTrack.MinMax(GridTrack.Fixed(Length.Zero), GridTrack.Fixed(Length.Percent(22)))),
        GridTrack.Variable("--site-reset-width"),
    ];

    private static readonly Group[] Sections = [
        new("Themes", ThemeGrid()),
        new("Surfaces and ink", Columns("Colour", "Light", "Dark"),
            Colour("Canvas", Colors.Canvas),
            Colour("Surface", Colors.Surface),
            Colour("Surface subtle", Colors.SurfaceSubtle),
            Colour("Surface raised", Colors.SurfaceRaised),
            Colour("Ink", Colors.Ink),
            Colour("Ink muted", Colors.InkMuted),
            Colour("Ink subtle", Colors.InkSubtle),
            Colour("Border", Colors.Border),
            Colour("Border strong", Colors.BorderStrong)),
        new("Actions and status", Columns("Colour", "Light", "Dark"),
            Colour("Accent", Colors.Accent),
            Colour("On accent", Colors.OnAccent),
            Colour("Accent soft", Colors.AccentSoft),
            Colour("Focus", Colors.Focus),
            Colour("Primary", Colors.Primary),
            Colour("On primary", Colors.OnPrimary),
            Colour("Success", Colors.Success),
            Colour("Warning", Colors.Warning),
            Colour("Danger", Colors.Danger)),
        new("Typography",
            Font("Body font", Tokens.Sans),
            Font("Heading font", Tokens.Heading),
            Font("Code font", Tokens.Mono),
            Columns("Text role", "Size (px)", "Weight"),
            Role("Display", TextRoles.Display),
            Role("Headline", TextRoles.Headline),
            Role("Title", TextRoles.Title),
            Role("Body", TextRoles.Body),
            Role("Small", TextRoles.Small)),
        new("Controls and styles",
            Pixels("Height", Tokens.ControlHeight, 24, 64),
            Pixels("Control padding", Tokens.ControlPadding, 0, 40),
            Pixels("Touch target", Tokens.TouchTarget, 24, 80),
            Pixels("Card padding", Tokens.CardPadding, 0, 64),
            Choice("Corner shape", Tokens.CornerShape, ["round", "squircle", "bevel", "scoop", "notch", "square"]),
            Choice("Label style", LabelStyle, ["plain", "mono"]),
            Choice("Active item", IndicatorStyle, ["rule", "fill"])),
        new("Corners and spacing",
            Pixels("Small radius", CoreTokens.RadiusSm, 0, 64),
            Pixels("Medium radius", CoreTokens.RadiusMd, 0, 64),
            Pixels("Large radius", CoreTokens.RadiusLg, 0, 64),
            Pixels("Space XS", CoreTokens.SpaceXs, 0, 128),
            Pixels("Space SM", CoreTokens.SpaceSm, 0, 128),
            Pixels("Space MD", CoreTokens.SpaceMd, 0, 128),
            Pixels("Space LG", CoreTokens.SpaceLg, 0, 128),
            Pixels("Space XL", CoreTokens.SpaceXl, 0, 128)),
        new("Motion",
            Choice("Motion profile", MotionStyles.Profile, [.. Profiles.Select(profile => profile.Values[MotionStyles.Profile])]),
            Text("Your device has reduced motion enabled.", style: TextStyle.Muted).Class("site-motion-reduced"),
            Column(crossAxisAlignment: CrossAxisAlignment.Start, spacing: 10, children: [
                Text("Try the controls", style: TextStyle.Title),
                Switch(new Signal<bool>("_skinAlerts"), "Notifications"),
                Popover("skin-frequency", Text("Choose frequency"),
                    RadioGroup(new Signal<string>("_skinFrequency"),
                        [new("now", "Immediately"), new("daily", "Daily"), new("weekly", "Weekly")],
                        "_skinFrequency", label: "Frequency")),
            ]).Class("site-motion-demo").Signals(new Signal<bool>("_skinAlerts"), true, ifMissing: true)
                .Signals(new Signal<string>("_skinFrequency"), "daily", ifMissing: true)),
        new("Site layout",
            Pixels("Content width", SiteLayoutTokens.SiteMeasure, 240, 3000),
            Pixels("Gutter", SiteLayoutTokens.SiteGutter, 0, 160),
            Pixels("Section padding", SiteLayoutTokens.SiteSectionPadding, 0, 240),
            Pixels("Gap", SiteLayoutTokens.SiteGap, 0, 160),
            Pixels("Gallery minimum", SiteLayoutTokens.SiteGalleryMinimum, 64, 1200),
            Ratio("Hero ratio", SiteLayoutTokens.SiteHeroRatio),
            Ratio("Overlay ratio", SiteLayoutTokens.SiteOverlayRatio),
            Ratio("Gallery ratio", SiteLayoutTokens.SiteGalleryRatio)),
    ];

    internal static IEnumerable<(Token Token, string Member)> Schema =>
        from section in Sections
        from control in section.Controls
        where control.Token is not null
        select (control.Token!, control.Member);

    protected override Widget Build() =>
        Dialog("site-settings", "Settings",
            body: Column(crossAxisAlignment: CrossAxisAlignment.Stretch, children: [
                Column(crossAxisAlignment: CrossAxisAlignment.Stretch, children: [
                    SectionPicker(),
                    ModeButtons(),
                ]).Class("site-skin-tools").Show(() => !CodeVisible.Value),
                .. Sections.Select(Panel),
                Column(crossAxisAlignment: CrossAxisAlignment.Stretch, key: "site-skin-source", children: [
                    Mono("").Class("site-skin-code").Attr("aria-live", "polite"),
                ]).Class("site-skin-panel").Attr("data-section", "C#")
                    .Show(() => CodeVisible.Value).Attr("data-effect", "$_skinCodeVisible && siteSkin.source()"),
                RawDialog("site-preview",
                    RawButton(Text("Return to settings"), command: Command.Close("site-preview")),
                    closedBy: DialogClosedBy.CloseRequest).Attr("aria-label", "Theme preview"),
            ]).Class("site-skin")
                .PersistedSignals(Section, Sections[0].Name, "site-section")
                .Signals(CodeVisible, false, ifMissing: true),
            actions: [
                AdaptiveButton(IconName.Refresh, "Reset", onPressed: Js("siteSkin.reset()"), variant: ButtonVariant.Ghost).Class("site-skin-reset"),
                AdaptiveButton(IconName.Eye, "Preview", command: Command.ShowModal("site-preview")),
                AdaptiveButton(IconName.Code, "Show C#", onPressed: Js("$_skinCodeVisible = true"))
                    .Class("site-skin-toggle").Attr("aria-controls", "site-skin-source")
                    .Show(() => !CodeVisible.Value),
                AdaptiveButton(IconName.ArrowLeft, "Back to editor", onPressed: Js("$_skinCodeVisible = false"))
                    .Show(() => CodeVisible.Value),
                AdaptiveButton(IconName.Copy, "Copy C#", onPressed: Js("siteSkin.copy()"), alternate: IconName.Check)
                    .Class("site-skin-copy").Attr("aria-live", "polite"),
                AdaptiveButton(IconName.Check, "Done", command: Command.Close("site-settings"), variant: ButtonVariant.Primary),
            ], compact: true)
        .Class("site-settings-dialog hw-t-drafting");

    private static Widget Panel(Group group)
    {
        var section = group.Name;
        return Column(crossAxisAlignment: CrossAxisAlignment.Stretch, children: [.. group.Controls.Select(c => c.View)])
            .Class("site-skin-panel").Attr("data-section", section)
            .Show(() => !CodeVisible.Value && Section.Value == section);
    }

    private static Widget SectionPicker() =>
        Select(Section, [.. Sections.Select(s => new ChoiceOption(s.Name, s.Name))])
            .Attr("aria-label", "Theme section").Attr("data-skin-section");

    private static Widget ModeButtons() =>
        Wrap(spacing: Space.Sm, runSpacing: Space.Sm, children: [
            Button("System", onPressed: Js("siteSkin.mode('system')"), variant: ButtonVariant.Outline).Class("site-mode-btn").Attr("data-mode", "system"),
            Button("Light", onPressed: Js("siteSkin.mode('light')"), variant: ButtonVariant.Outline).Class("site-mode-btn").Attr("data-mode", "light"),
            Button("Dark", onPressed: Js("siteSkin.mode('dark')"), variant: ButtonVariant.Outline).Class("site-mode-btn").Attr("data-mode", "dark"),
        ]);

    private static Widget ThemeGrid() =>
        Wrap(spacing: Space.Sm, runSpacing: Space.Sm, children: [.. Skins.Select(Preview)])
            .Class("site-skin-grid")
            .GridColumns(GridTrack.Repeat(2, FlexibleTrack));

    private static Widget Preview(SkinChoice skin)
    {
        Widget face = Column(crossAxisAlignment: CrossAxisAlignment.Start, spacing: 6, children: [
            Text(skin.Label, style: TextStyle.Title),
            Text(skin.Blurb, style: TextStyle.Small).Class("site-skin-blurb"),
            Row(mainAxisSize: MainAxisSize.Min, spacing: 4, children: [
                Container(width: Length.Px(18), height: Length.Px(18), color: Colors.Accent, radius: CoreTokens.RadiusSm),
                Container(width: Length.Px(18), height: Length.Px(18), color: Colors.Primary, radius: CoreTokens.RadiusSm),
                Container(width: Length.Px(18), height: Length.Px(18), color: Colors.SurfaceSubtle, radius: CoreTokens.RadiusSm,
                    border: new BorderSide(Colors.Border, 1)),
            ]),
        ]);
        var shown = skin.Theme is { } theme ? Theme(theme, Container(child: face).Class("site-skin-face")) : Container(child: face).Class("site-skin-face");
        return Button(shown, onPressed: Js("siteSkin.choose(evt.currentTarget.dataset.skin)"), variant: ButtonVariant.Outline)
            .Class("site-skin-card")
            .Attr("data-skin", skin.Name);
    }


    private static Widget Columns(string label, string first, string second) =>
        Row(children: [Text(label), Text(first), Text(second)])
            .Class("site-skin-row site-skin-columns")
            .GridColumns(SettingTracks);

    private static Control Setting(string label, Token token, string member, Widget control, Widget? other = null)
    {
        control = control.Attr("data-skin-var", token.Property);
        if (token is LengthToken) control = FieldAffix(control, suffix: "px");
        if (other is null) control = control.GridColumnSpan(2);
        var view = Column(crossAxisAlignment: CrossAxisAlignment.Stretch, children: [
            Text(label), control, other,
            IconButton(IconName.Refresh, $"Reset {label}").Class("site-skin-clear"),
        ]).Class("site-skin-row")
          .GridColumns(SettingTracks)
          .Attr("data-setting");
        if (token is ColorToken colour && Drafting.Theme.Colors[colour].Dark is null)
            view = view.Attr("data-auto", Drafting.Theme.Colors[colour].Light);
        return new(view, token, member);
    }

    private static Signal<string> Bind(string member, string suffix = "") =>
        new("_skin" + member.Replace(".", "") + suffix);

    private static Control Colour(string label, ColorToken token, [CallerArgumentExpression(nameof(token))] string member = "")
    {
        Widget Swatch(string mode) => TextField(Bind(member, mode), type: InputType.Color)
            .Attr("aria-label", $"{label} ({mode})").Attr("data-scheme", mode);
        return Setting(label, token, member, Swatch("light"), Swatch("dark").Attr("data-skin-var", token.Property));
    }

    private static Control Pixels(string label, LengthToken token, int min, int max,
        [CallerArgumentExpression(nameof(token))] string member = "")
    {
        var field = TextField(Bind(member), type: InputType.Number, min: $"{min}", max: $"{max}", step: "any")
            .Attr("aria-label", label + " (px)");
        return Setting(label, token, member, field);
    }

    private static Control Role(string label, TextRole token, [CallerArgumentExpression(nameof(token))] string member = "") =>
        Setting(label, token, member,
            TextField(Bind(member), type: InputType.Number, min: "8", max: "120", step: "any")
                .Attr("aria-label", label + " size (px)").Attr("data-part", "-size"),
            Select(Bind(member, "Weight"), [.. Enumerable.Range(1, 9).Select(i => new ChoiceOption($"{i}00", $"{i}00"))])
                .Attr("aria-label", label + " weight").Attr("data-part", "-weight").Attr("data-skin-var", token.Property));

    private static Control Font(string label, FontToken token, [CallerArgumentExpression(nameof(token))] string member = "") =>
        Setting(label, token, member, Select(Bind(member), [
            .. (token == Tokens.Heading ? new[] { new ChoiceOption("var(--hw-font-family)", "Follow body") } : Array.Empty<ChoiceOption>()),
            new("ui-sans-serif, system-ui, -apple-system, sans-serif", "System sans"),
            new("system-ui, -apple-system, sans-serif", "Sans"),
            new("Georgia, 'Times New Roman', serif", "Serif"),
            new("ui-monospace, 'SFMono-Regular', Menlo, monospace", "System mono"),
            new("'Courier New', monospace", "Courier"),
        ]).Attr("aria-label", label));

    private static Control Choice(string label, KeywordToken token, string[] values,
        [CallerArgumentExpression(nameof(token))] string member = "") =>
        Setting(label, token, member, Select(Bind(member), [.. values.Select(v =>
            new ChoiceOption(v, char.ToUpperInvariant(v[0]) + v[1..]))]).Attr("aria-label", label));

    private static Control Ratio(string label, KeywordToken token, [CallerArgumentExpression(nameof(token))] string member = "") =>
        Setting(label, token, member, TextField(Bind(member), required: true, pattern: @"[1-9]\d*\s*/\s*[1-9]\d*")
            .Attr("aria-label", label).Attr("title", "Enter a ratio such as 4 / 3"));
}
