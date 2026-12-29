namespace Demo.Pages;

/// <summary>
/// A file upload as the web designs it: a plain form that posts as <c>multipart/form-data</c>, with no signal for the file.
/// The endpoint reads the file from <c>form.Files</c>. The demo keeps nothing, so it only reports what arrived.
/// </summary>
public static partial class AttachmentUpload
{
    public static Widget Panel() => Kit.Panel("Attachment", PostForm(new Upload(), multipart: true, children: [
        Field("File", FileField("attachment", accept: "image/*,.pdf", required: true), hint: "An image or a PDF."),
        SubmitButton("Upload"),
    ]));

    [Route("POST /forms/attachment")]
    public sealed partial record Upload
    {
        public static async Task<Page> Handle(Upload route, HttpRequest http)
        {
            var form = await http.ReadFormAsync(http.HttpContext.RequestAborted);
            return form.Files.GetFile("attachment") is { Length: > 0 } file
                ? new AttachmentReceived($"Received {file.FileName} ({file.Length} bytes).")
                : new AttachmentReceived("No file arrived.");
        }
    }
}

/// <summary>The page that a native upload lands on.</summary>
public sealed record AttachmentReceived(string Message) : Page
{
    public override bool DocumentScroll => false;
    public override string Title => "Attachment";

    protected override Widget Scaffold() =>
        Column(crossAxisAlignment: CrossAxisAlignment.Start, spacing: 12, children: [
            SectionTitle("Attachment"),
            Text(Message, key: "attachment-result"),
            Link("/forms", Text("Back to the forms"), navigation: LinkNavigation.Document),
        ]);
}
