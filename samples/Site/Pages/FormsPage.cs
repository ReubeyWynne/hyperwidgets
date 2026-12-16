using Site.Docs;
namespace Site.Pages;

public sealed partial record FormsPage(SiteOrigin Origin) : Page
{
    public override string Title => "Forms | hyperwidgets";
    public override PageMetadata Metadata => MetadataFor(Origin, "/forms",
        "Typed inputs, client constraint checks, file uploads and server validation errors in Hyper.UI.");

    protected override Widget Scaffold() =>
        Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 20, children: [
            Column(crossAxisAlignment: CrossAxisAlignment.Start, spacing: 8, children: [
                Row(mainAxisSize: MainAxisSize.Min, spacing: 6, children: [
                    Link(new HomePage.Show(), Text("Overview")),
                    Text("/"),
                    Text("Forms"),
                ]).Class("site-breadcrumbs"),
                Headline("Forms and validation"),
                Text("Controls bind typed Datastar signals. The browser validates required, min, max and pattern attributes first, then the Region command validates on the server.",
                    style: TextStyle.Muted),
            ]),
            Split(
                Breakpoint.Lg,
                primary: new FormsDemoRegion(),
                secondary: ValidationFlowPanel(),
                secondaryWidth: Length.Rem(19),
                spacing: Space.Lg),
            Panel("Source for a failed submission", Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 16, children: [
                Text("Submit 0.0.0 as the version tag. The command returns the form again with the error passed to the field.", style: TextStyle.Muted),
                SourceExamples.FormHandler.Build(),
                SourceExamples.FormField.Build(),
            ])),
        ]);

    private static Widget ValidationFlowPanel() =>
        Panel("Validation flow", Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 12, children: [
            Column(crossAxisAlignment: CrossAxisAlignment.Start, spacing: 4, children: [
                Label("Client constraints"),
                Text("SubmitButton submits raw HTML5 validation (required, min, max, pattern, accept) before Datastar sends anything.", style: TextStyle.Muted),
            ]),
            Rule(),
            Column(crossAxisAlignment: CrossAxisAlignment.Start, spacing: 4, children: [
                Label("Typed Signal binding"),
                Text("Read strings, ints, DateOnly, bools and UploadedFile[] cleanly from Signals in any [Command] or route.", style: TextStyle.Muted),
            ]),
            Rule(),
            Column(crossAxisAlignment: CrossAxisAlignment.Start, spacing: 4, children: [
                Label("Accessible Field errors"),
                Text("Pass error back into Field(...) to link aria-describedby and set aria-invalid=\"true\" across one round trip.", style: TextStyle.Muted),
            ]),
            Rule(),
            Link("/docs/kit#typed-inputs-files-and-forms", Text("Read forms guide"), navigation: LinkNavigation.Document)
                .Class("ui-btn ui-outline"),
        ]));

    [Route("GET /forms")]
    public sealed partial record Show
    {
        public static FormsPage Handle(Show route, SiteOrigin origin) => new(origin);
    }
}

[Region("/regions/forms-demo")]
public sealed partial record FormsDemoRegion : Region
{
    private static readonly Signal<string> ReleaseTag = new("formReleaseTag");
    private static readonly Signal<int> RolloutPercent = new("formRolloutPercent");
    private static readonly Signal<DateOnly> ShipDate = new("formShipDate");
    private static readonly Signal<string> Channel = new("formChannel");
    private static readonly Signal<string> Strategy = new("formStrategy");
    private static readonly Signal<string> Notes = new("formNotes");
    private static readonly Signal<bool> Confirm = new("formConfirm");
    private static readonly Signal<UploadedFile[]> Manifest = new("formManifest");

    private static readonly ChoiceOption[] Channels =
    [
        new("preview", "NuGet prerelease"),
        new("stable", "NuGet stable"),
        new("canary", "Internal feed"),
    ];

    private static readonly ChoiceOption[] Strategies =
    [
        new("rolling", "Rolling deploy"),
        new("single", "Single machine"),
    ];

    protected override Widget Placeholder() => Text("Loading release form...", style: TextStyle.Muted);

    [Load]
    public Widget Load() => BuildForm();

    [Command("POST /")]
    public Patch Submit(Signals signals)
    {
        var tag = (signals.Get(ReleaseTag) ?? "").Trim();
        var percent = signals.Get(RolloutPercent);
        var shipDate = signals.Get(ShipDate);
        var channel = signals.Get(Channel) ?? "preview";
        var strategy = signals.Get(Strategy) ?? "rolling";
        var notes = (signals.Get(Notes) ?? "").Trim();
        var confirmed = signals.Get(Confirm);
        var file = signals.Get(Manifest)?.FirstOrDefault();

        string? tagError = null;
        string? percentError = null;
        string? confirmError = null;

        if (tag.Length == 0 || tag.Contains(' '))
            tagError = "Enter a version tag without spaces, such as 0.1.0-preview.1.";
        else if (string.Equals(tag, "0.0.0", StringComparison.Ordinal))
            tagError = "Server validation rejected 0.0.0 as a reserved placeholder version.";

        if (percent is < 1 or > 100)
            percentError = "Enter a rollout percentage between 1 and 100.";

        if (!confirmed)
            confirmError = "Confirm that tests and package checks passed.";

        if (tagError is not null || percentError is not null || confirmError is not null)
            return Replace(BuildForm(tagError, percentError, confirmError, null));

        var fileSummary = file is null
            ? "no manifest attached"
            : $"manifest {file.Name} ({file.ReadBytes().Length:N0} bytes)";
        var noteSummary = notes.Length == 0 ? "" : $" Notes: {notes}.";
        var confirmation = Card(Column(crossAxisAlignment: CrossAxisAlignment.Start, spacing: 6, children: [
            StatusDot(Status.Success, $"Validated release {tag}"),
            Text($"Channel: {channel}, rollout: {percent}% ({strategy}), target date: {shipDate:d MMMM yyyy}, {fileSummary}.{noteSummary}",
                style: TextStyle.Muted),
        ]));

        return Replace(BuildForm(null, null, null, confirmation));
    }

    [Command("POST /reset")]
    public Patch Reset() =>
        Replace(BuildForm())
        + Patch.Signals(ReleaseTag, "0.1.0-preview.1")
        + Patch.Signals(RolloutPercent, 25)
        + Patch.Signals(ShipDate, DateOnly.FromDateTime(DateTime.UtcNow.AddDays(3)))
        + Patch.Signals(Channel, "preview")
        + Patch.Signals(Strategy, "rolling")
        + Patch.Signals(Notes, "")
        + Patch.Signals(Confirm, true)
        + Patch.Signals(Manifest, []);

    private Widget BuildForm(
        string? tagError = null,
        string? percentError = null,
        string? confirmError = null,
        Widget? confirmation = null) =>
        Card(Form(spacing: Space.Md, onSubmit: Actions.Submit(), children: [
            Field("Version tag",
                TextField(ReleaseTag, placeholder: "0.1.0-preview.1", required: true, name: "tag"),
                hint: "Try 0.0.0 to trigger a server-side validation error.",
                error: tagError),
            Field("Rollout percentage",
                InputField(RolloutPercent, required: true, min: "1", max: "100", step: "1", name: "percent"),
                hint: "From 1 to 100.",
                error: percentError),
            Field("Target ship date",
                InputField(ShipDate, required: true, name: "shipDate")),
            Field("Package channel",
                Select(Channel, Channels, required: true, name: "channel")),
            Field("Deployment strategy",
                RadioGroup(Strategy, Strategies, name: "strategy", label: "Deployment strategy")),
            Field("Release notes",
                TextArea(Notes, rows: 3, maxLength: 240, placeholder: "Summary of changes", name: "notes")),
            Field("Optional manifest",
                FileField(Manifest, accept: ".json,.txt,.md", name: "manifest"),
                hint: "Reads file metadata and bytes through UploadedFile[]."),
            Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 4, children: [
                Checkbox(Confirm, "Package smoke tests and AOT checks passed"),
                confirmError is not null ? Text(confirmError).Class("ui-hint ui-error") : null,
            ]),
            Wrap(spacing: Space.Sm, runSpacing: Space.Sm, children: [
                SubmitButton("Submit release"),
                Button("Reset", onPressed: Actions.Reset(), variant: ButtonVariant.Outline),
            ]),
            confirmation,
        ]).Signals(InitialSignalsJson(), ifMissing: true));

    private static string InitialSignalsJson() =>
        $$"""{formReleaseTag: '0.1.0-preview.1', formRolloutPercent: 25, formShipDate: '{{DateOnly.FromDateTime(DateTime.UtcNow.AddDays(3)):yyyy-MM-dd}}', formChannel: 'preview', formStrategy: 'rolling', formNotes: '', formConfirm: true, formManifest: []}""";
}
