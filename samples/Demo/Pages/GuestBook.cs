namespace Demo.Pages;

/// <summary>Names in the order that they signed, with a dialog whose form sends its own fields and closes once it is saved.</summary>
public static partial class GuestBook
{
    private const string List = "guest-list";
    private const string SignDialog = "guest-sign";
    private const string NameField = "guest";

    public static Widget Panel() => Kit.Panel("Guest book", Column(crossAxisAlignment: CrossAxisAlignment.Start, spacing: 12, children: [
        Column(key: List, spacing: 4, children: [Text("Ada Lovelace", key: "guest-ada")]),
        Button("Sign the guest book", command: Command.ShowModal(SignDialog)),
        Dialog(SignDialog, "Sign the guest book", Form([
            Field("Name", FormTextInput(new FieldPath(NameField), required: true)),
            SubmitButton("Sign", name: "op", value: "sign"),
        ], onSubmit: Submit(new Sign()), key: "guest-form")),
    ]));

    /// <summary>Adds the name to the open page. The demo doesn't keep it.</summary>
    [Route("POST /forms/guests")]
    public sealed partial record Sign
    {
        public static async Task<PatchOrDocument> Handle(Sign route, HttpRequest http)
        {
            var form = await http.ReadFormAsync(http.HttpContext.RequestAborted);
            var changes = Patch.Append(List, Text(form[NameField].ToString(), key: Key.From($"guest-{Guid.NewGuid():N}")))
                + Patch.Run(Command.Close(SignDialog));
            return changes.WithDocumentAt(new FormsPage());
        }
    }
}
