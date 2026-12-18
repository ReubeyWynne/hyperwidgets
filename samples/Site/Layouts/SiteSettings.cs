namespace Site.Layouts;

/// <summary>
/// The settings dialog. It swaps the page between themes, which only differ in token values, and edits single
/// tokens live. Everything happens in the browser through <c>siteSkin</c> in <c>SiteUi.Script</c>, so the server
/// renders the same HTML for every visitor.
/// </summary>
public sealed record SiteSettingsDialog : Component
{
    private static readonly Signal<string> Accent = new("skinAccent");
    private static readonly Signal<string> Radius = new("skinRadius");
    private static readonly Signal<string> Height = new("skinHeight");
    private static readonly Signal<string> Padding = new("skinPadding");
    private static readonly Signal<string> Font = new("skinFont");
    private static readonly Signal<string> Corner = new("skinCorner");
    private static readonly Signal<string> Panel = new("skinPanel");
    private static readonly Signal<string> Label = new("skinLabel");
    private static readonly Signal<string> Indicator = new("skinIndicator");

    protected override Widget Build() =>
        Dialog("site-settings", "Settings",
            body: Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 18, children: [
                Section("Colour mode", "Follows your system unless you pick one.", ModeButtons()),
                Section("Theme", "The same page and the same HTML. Only the token values change.", ThemeGrid()),
                Section("Token editor", "Each control sets one token on the page, live. Copy the result as C#.", Editor()),
            ]).Class("site-skin"),
            actions: [
                Button("Reset", onPressed: Js("siteSkin.reset()"), variant: ButtonVariant.Outline),
                Button("Close", variant: ButtonVariant.Ghost, command: Command.Close("site-settings")),
            ])
        .Class("site-settings-dialog");

    private static Widget Section(string title, string hint, Widget body) =>
        Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 8, children: [
            Text(title, style: TextStyle.Title),
            Text(hint, style: TextStyle.Muted),
            body,
        ]);

    private static Widget ModeButtons() =>
        Wrap(spacing: Space.Sm, runSpacing: Space.Sm, children: [
            Button("System", onPressed: Js("siteSkin.mode('system')"), variant: ButtonVariant.Outline).Class("site-mode-btn").Attr("data-mode", "system"),
            Button("Light", onPressed: Js("siteSkin.mode('light')"), variant: ButtonVariant.Outline).Class("site-mode-btn").Attr("data-mode", "light"),
            Button("Dark", onPressed: Js("siteSkin.mode('dark')"), variant: ButtonVariant.Outline).Class("site-mode-btn").Attr("data-mode", "dark"),
        ]);

    private static Widget ThemeGrid() =>
        Wrap(spacing: Space.Sm, runSpacing: Space.Sm, children: [.. Skins.Select(Preview)]).Class("site-skin-grid");

    private static Widget Preview(SkinChoice skin)
    {
        Widget face = Column(crossAxisAlignment: CrossAxisAlignment.Start, spacing: 6, children: [
            Text(skin.Label, style: TextStyle.Title),
            Text(skin.Blurb, style: TextStyle.Small),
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

    private static Widget Editor() =>
        Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 12, children: [
            Field("Accent colour", TextField(Accent, type: InputType.Color).On("input", Js("siteSkin.set('--ui-accent', evt.target.value)")).Attr("data-skin-var", "--ui-accent")),
            Field("Corner radius", TextField(Radius, type: InputType.Range, min: "0", max: "20", step: "1").On("input", Js("siteSkin.radius(evt.target.value)")).Attr("data-skin-var", "radius")),
            Field("Control height", TextField(Height, type: InputType.Range, min: "26", max: "48", step: "1").On("input", Js("siteSkin.set('--ui-control-h', evt.target.value + 'px')")).Attr("data-skin-var", "--ui-control-h")),
            Field("Card padding", TextField(Padding, type: InputType.Range, min: "6", max: "36", step: "1").On("input", Js("siteSkin.set('--ui-card-pad', evt.target.value + 'px')")).Attr("data-skin-var", "--ui-card-pad")),
            Field("Font", Select(Font, [new("system-ui, -apple-system, sans-serif", "Sans"), new("Georgia, 'Times New Roman', serif", "Serif"), new("ui-monospace, 'SFMono-Regular', Menlo, monospace", "Mono")])
                .On("change", Js("siteSkin.set('--hw-font-family', evt.target.value)")).Attr("data-skin-var", "--hw-font-family")),
            Field("Corner shape", Select(Corner, [new("round", "Round"), new("squircle", "Squircle"), new("bevel", "Bevel"), new("scoop", "Scoop"), new("notch", "Notch"), new("square", "Square")])
                .On("change", Js("siteSkin.set('--ui-corner-shape', evt.target.value)")).Attr("data-skin-var", "--ui-corner-shape")),
            Field("Panel style", Select(Panel, [new("boxed", "Boxed"), new("ruled", "Ruled")])
                .On("change", Js("siteSkin.set('--ui-panel', evt.target.value)")).Attr("data-skin-var", "--ui-panel")),
            Field("Label style", Select(Label, [new("plain", "Plain"), new("mono", "Mono capitals")])
                .On("change", Js("siteSkin.set('--ui-label', evt.target.value)")).Attr("data-skin-var", "--ui-label")),
            Field("Active item", Select(Indicator, [new("rule", "Rule"), new("fill", "Fill")])
                .On("change", Js("siteSkin.set('--ui-indicator', evt.target.value)")).Attr("data-skin-var", "--ui-indicator")),
            Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 6, children: [
                Text("The same change in C#", style: TextStyle.Title),
                Mono("Drafting.Theme").Class("site-skin-code"),
                Button("Copy C#", onPressed: Js("siteSkin.copy()"), variant: ButtonVariant.Outline),
            ]),
        ]).Signals(Accent, "#0f766e", ifMissing: true).Signals(Radius, "2", ifMissing: true)
          .Signals(Height, "32", ifMissing: true).Signals(Padding, "14", ifMissing: true)
          .Signals(Font, "system-ui, -apple-system, sans-serif", ifMissing: true).Signals(Corner, "round", ifMissing: true)
          .Signals(Panel, "boxed", ifMissing: true).Signals(Label, "plain", ifMissing: true).Signals(Indicator, "rule", ifMissing: true);
}
