namespace Site.Pages;

/// <summary>
/// A support form. The browser counts characters, reveals the token and shows the phone field without a request.
/// The command takes the signals and the services that it needs as parameters, and the desk decides the outcome.
/// </summary>
[Region("/regions/support")]
public sealed partial record SupportRegion : Region
{
    private static readonly Signal<string> Message = new("supportMessage");
    private static readonly Signal<string> Token = new("_supportToken");
    private static readonly Signal<string> Contact = new("supportContact");
    private static readonly Signal<string> Phone = new("supportPhone");

    private static readonly ChoiceOption[] ContactChoices = [new("email", "Email"), new("phone", "Phone")];

    private static readonly Key Result = "support-result";
    private static readonly Key Pane = "support-wire";

    protected override Widget Placeholder() => Text("Loading the form...", style: TextStyle.Muted);

    // excerpt: form
    [Load]
    public Widget Load() =>
        Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 16, children: [
            Form(spacing: Space.Md, onSubmit: Actions.Send(), children: [
                Field("What went wrong?", TextArea(Message, rows: 4, maxLength: 240, required: true, name: "message")),
                new CharacterCount(Message, 240),
                new SecretField("API token", Token, "It stays in this browser and is never sent to the server."),
                RadioGroup(Contact, ContactChoices, name: "contact", label: "Contact me by"),
                Field("Phone number", TextField(Phone, type: InputType.Tel, name: "phone", autocomplete: "tel"))
                    .Show(() => Contact.Value == "phone"),
                SubmitButton("Send ticket"),
                Container(key: Result, child: Text("", style: TextStyle.Muted)),
            ]),
            Wire.Idle(Pane, "Send the form to see what the server returns. Typing, counting and showing the token never reach it."),
        ]).Signals(Message, "", ifMissing: true).Signals(Token, "", ifMissing: true)
          .Signals(Contact, "email", ifMissing: true).Signals(Phone, "", ifMissing: true);
    // end excerpt

    // excerpt: send
    [Command("POST /")]
    public async Task<Patch> Send(string message, string contact, string phone, TicketDesk desk, WireEcho wire)
    {
        Widget result = desk.File(message, contact, phone) switch
        {
            TicketOutcome.Filed(var via) => StatusDot(Status.Success, $"Ticket received. We will reply by {via}."),
            TicketOutcome.Rejected(var reason) => Text(reason).Class("ui-hint ui-error"),
            _ => throw new InvalidOperationException("Unknown ticket outcome."),
        };
        return await wire.Echo(Patch.Widgets(Container(key: Result, child: result)), Pane,
            "The browser checked the form first. The server then checked the rules that only it can.");
    }
    // end excerpt
}

/// <summary>A counter that follows a text signal in the browser.</summary>
public sealed partial record CharacterCount(Signal<string> Source, int Max) : Component
{
    protected override Widget Build() =>
        Text(() => $"{Source.Value.Length} of {Max} characters", style: TextStyle.Muted);
}

/// <summary>A password field with a Show button. Whether the value is visible is browser-only state of its own.</summary>
public sealed partial record SecretField(string Label, Signal<string> Value, string Hint) : Component
{
    private Signal<bool> Shown => new(Value.Name + "Shown");

    protected override Widget Build()
    {
        var shown = Shown;
        var id = Value.Name;
        return Field(Label, Row(spacing: 8, children: [
            Expanded(TextField(Value, type: InputType.Password, name: "token", autocomplete: "off", key: id)
                .AttrFrom("type", () => shown.Value ? "text" : "password")),
            Button("Show", onPressed: Js(() => shown.Value = !shown.Value), variant: ButtonVariant.Outline),
        ]), controlId: id, hint: Hint).Signals(shown, false, ifMissing: true);
    }
}
